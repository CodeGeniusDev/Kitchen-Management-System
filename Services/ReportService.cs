using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Report queries. Shared rules (never duplicated):
///  - Revenue = OrderMetrics.RevenueFilter (Completed only); pipeline = Pending+Preparing.
///  - Purchase totals = line-based SUM(qty*unitCost) — stored TotalAmount can differ.
///  - Stock signs follow Inventory movement rules: Purchase +, Sale/Wastage -, Adjustment by
///    "ADJ:-" prefix; "ORD-{id}:REV" rows are positive Adjustments (order restores).
///
/// Staff (isManager=false): money columns are never projected (unit cost, stock value,
/// PO values) — enforced here, not just hidden in views.
/// </summary>
public class ReportService : IReportService
{
    private readonly KitchenDbContext _db;

    public ReportService(KitchenDbContext db) => _db = db;

    // =========================================================
    // INVENTORY REPORT (snapshot of "now" - no date range)
    // =========================================================

    private sealed class InvRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public int CategoryId { get; set; }
        public string Category { get; set; } = "";
        public string Unit { get; set; } = "";
        public decimal Stock { get; set; }
        public decimal ReorderLevel { get; set; }
        public decimal CostPerUnit { get; set; }
    }

    private IQueryable<InvRow> InventoryBase(ReportFilter f)
    {
        var q =
            from i in _db.Ingredients
            join c in _db.Categories on i.CategoryId equals c.Id
            select new InvRow
            {
                Id = i.Id,
                Name = i.Name,
                CategoryId = i.CategoryId,
                Category = c.Name,
                Unit = i.Unit,
                ReorderLevel = i.ReorderLevel,
                CostPerUnit = i.CostPerUnit,
                Stock = i.Inventories.Sum(inv => (decimal?)inv.QuantityInStock) ?? 0m
            };

        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            q = q.Where(x => x.Name.Contains(s) || x.Category.Contains(s));
        }
        if (f.CategoryId.HasValue)
            q = q.Where(x => x.CategoryId == f.CategoryId.Value);

        q = f.StockStatus switch
        {
            "out" => q.Where(x => x.Stock <= 0),
            "low" => q.Where(x => x.Stock > 0 && x.Stock <= x.ReorderLevel),
            "instock" => q.Where(x => x.Stock > x.ReorderLevel),
            _ => q
        };
        return q;
    }

    private static string InvStatus(InvRow x) =>
        x.Stock <= 0 ? "Out" : x.Stock <= x.ReorderLevel ? "Low" : "In stock";

    private static IQueryable<InvRow> InventorySorted(IQueryable<InvRow> q, string sort) => sort switch
    {
        "name_desc" => q.OrderByDescending(x => x.Name),
        "stock" => q.OrderBy(x => x.Stock),
        "stock_desc" => q.OrderByDescending(x => x.Stock),
        "value_desc" => q.OrderByDescending(x => x.Stock * x.CostPerUnit),
        _ => q.OrderBy(x => x.Name)
    };

    private static InventoryReportRow ToInvDto(InvRow x, bool isManager) => new()
    {
        Id = x.Id, Name = x.Name, Category = x.Category, Unit = x.Unit,
        Stock = x.Stock, ReorderLevel = x.ReorderLevel, Status = InvStatus(x),
        UnitCost = isManager ? x.CostPerUnit : null,
        StockValue = isManager ? x.Stock * x.CostPerUnit : null
    };

    public async Task<InventoryReport> GetInventoryReportAsync(ReportFilter f, bool isManager, bool isPrint)
    {
        var report = new InventoryReport { Filter = f, IsPrint = isPrint };
        report.Categories = await _db.Categories
            .OrderBy(c => c.Name)
            .Select(c => new CategoryOption(c.Id, c.Name))
            .ToListAsync();

        var q = InventoryBase(f);
        var total = await q.CountAsync();
        report.TotalCount = total;

        var stats = await q.GroupBy(_ => 1).Select(g => new
        {
            Low = g.Count(x => x.Stock > 0 && x.Stock <= x.ReorderLevel),
            Out = g.Count(x => x.Stock <= 0),
            Value = g.Sum(x => (decimal?)(x.Stock * x.CostPerUnit)) ?? 0m
        }).FirstOrDefaultAsync();
        report.IngredientCount = total;
        report.LowCount = stats?.Low ?? 0;
        report.OutCount = stats?.Out ?? 0;
        report.TotalStockValue = isManager ? stats?.Value : null;

        q = InventorySorted(q, f.Sort);

        IEnumerable<InvRow> rows;
        if (isPrint)
        {
            rows = await q.Take(ReportPresets.PrintRowLimit + 1).ToListAsync();
            report.PrintLimitHit = rows.Count() > ReportPresets.PrintRowLimit;
        }
        else
        {
            var size = Math.Clamp(f.PageSize, 10, 100);
            report.PageSize = size;
            report.Page = Math.Max(1, f.Page);
            report.TotalPages = Math.Max(1, (int)Math.Ceiling(total / (double)size));
            rows = await q.Skip((report.Page - 1) * size).Take(size).ToListAsync();
        }
        report.Items = rows.Take(ReportPresets.PrintRowLimit).Select(x => ToInvDto(x, isManager)).ToList();
        return report;
    }

    public async IAsyncEnumerable<InventoryReportRow> ExportInventoryAsync(ReportFilter f, bool isManager)
    {
        var q = InventorySorted(InventoryBase(f), f.Sort)
            .Take(ReportPresets.ExportRowLimit);
        await foreach (var x in q.AsAsyncEnumerable())
            yield return ToInvDto(x, isManager);
    }

    // =========================================================
    // PURCHASE REPORT (line-based totals - same as dashboard)
    // =========================================================

    private IQueryable<PurchaseReportRow> PurchaseRows(ReportFilter f, ReportRange range)
    {
        var q =
            from p in _db.Purchases
            join s in _db.Suppliers on p.SupplierId equals s.Id
            where p.PurchaseDate >= range.Start && p.PurchaseDate < range.EndExclusive
            select new
            {
                p.Id, p.SupplierId, p.PurchaseDate, Supplier = s.Name, p.Status,
                ItemCount = p.PurchaseItems.Count,
                Total = p.PurchaseItems.Sum(pi => (decimal?)(pi.Quantity * pi.UnitCost)) ?? 0m
            };

        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            q = q.Where(x => x.Supplier.Contains(s) || x.Id.ToString().Contains(s));
        }
        if (!string.IsNullOrWhiteSpace(f.Status) && Enum.TryParse<PurchaseStatus>(f.Status, true, out var st))
            q = q.Where(x => x.Status == st);
        if (f.SupplierId.HasValue)
            q = q.Where(x => x.SupplierId == f.SupplierId.Value);

        return q.Select(x => new PurchaseReportRow
        {
            Id = x.Id, PurchaseDate = x.PurchaseDate, Supplier = x.Supplier,
            Status = x.Status.ToString(), ItemCount = x.ItemCount, Total = x.Total
        });
    }

    private static IQueryable<PurchaseReportRow> PurchaseSorted(IQueryable<PurchaseReportRow> q, string sort) => sort switch
    {
        "date_asc" => q.OrderBy(x => x.PurchaseDate),
        "total_desc" => q.OrderByDescending(x => x.Total),
        "total" => q.OrderBy(x => x.Total),
        "supplier" => q.OrderBy(x => x.Supplier),
        _ => q.OrderByDescending(x => x.PurchaseDate).ThenByDescending(x => x.Id)
    };

    public async Task<PurchaseReport> GetPurchaseReportAsync(ReportFilter f, ReportRange range, bool isPrint)
    {
        var report = new PurchaseReport { Filter = f, IsPrint = isPrint, RangeLabel = range.Label, RangeError = range.Error };
        if (range.Error != null) return report;

        report.Suppliers = await _db.Suppliers
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new SupplierOption { Id = s.Id, Name = s.Name })
            .ToListAsync();

        var q = PurchaseRows(f, range);

        // Summaries over the same filtered set.
        var stats = await q.GroupBy(_ => 1).Select(g => new
        {
            Count = g.Count(),
            Received = g.Where(x => x.Status == "Received").Sum(x => (decimal?)x.Total) ?? 0m,
            Awaiting = g.Where(x => x.Status == "Ordered").Sum(x => (decimal?)x.Total) ?? 0m,
            Cancelled = g.Count(x => x.Status == "Cancelled")
        }).FirstOrDefaultAsync();
        report.PurchaseCount = stats?.Count ?? 0;
        report.ReceivedSpent = stats?.Received ?? 0m;
        report.AwaitingValue = stats?.Awaiting ?? 0m;
        report.CancelledCount = stats?.Cancelled ?? 0;

        q = PurchaseSorted(q, f.Sort);

        if (isPrint)
        {
            var all = await q.Take(ReportPresets.PrintRowLimit + 1).ToListAsync();
            report.PrintLimitHit = all.Count > ReportPresets.PrintRowLimit;
            report.Items = all.Take(ReportPresets.PrintRowLimit).ToList();
            report.TotalCount = all.Count;
        }
        else
        {
            var total = await q.CountAsync();
            var size = Math.Clamp(f.PageSize, 10, 100);
            report.PageSize = size;
            report.Page = Math.Max(1, f.Page);
            report.TotalPages = Math.Max(1, (int)Math.Ceiling(total / (double)size));
            report.TotalCount = total;
            report.Items = await q.Skip((report.Page - 1) * size).Take(size).ToListAsync();
        }
        return report;
    }

    public async IAsyncEnumerable<PurchaseReportRow> ExportPurchasesAsync(ReportFilter f, ReportRange range)
    {
        var q = PurchaseSorted(PurchaseRows(f, range), f.Sort)
            .Take(ReportPresets.ExportRowLimit);
        await foreach (var x in q.AsAsyncEnumerable())
            yield return x;
    }

    // =========================================================
    // ORDER REPORT (revenue = Completed only, via OrderMetrics)
    // =========================================================

    /// <summary>Orders in range with the report filters applied (shared by rows + summaries).</summary>
    private IQueryable<Order> OrderBase(ReportFilter f, ReportRange range)
    {
        var q = _db.Orders.Where(o => o.OrderDate >= range.Start && o.OrderDate < range.EndExclusive);
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            q = q.Where(o => o.Id.ToString().Contains(s)
                || (o.Notes != null && o.Notes.Contains(s))
                || _db.Customers.Any(c => c.Id == o.CustomerId && c.Name.Contains(s)));
        }
        if (!string.IsNullOrWhiteSpace(f.Status) && Enum.TryParse<OrderStatus>(f.Status, true, out var st))
            q = q.Where(o => o.Status == st);
        if (f.CustomerId.HasValue)
            q = q.Where(o => o.CustomerId == f.CustomerId.Value);
        return q;
    }

    private IQueryable<OrderReportRow> OrderRows(ReportFilter f, ReportRange range)
    {
        var q =
            from o in OrderBase(f, range)
            join c in _db.Customers on o.CustomerId equals c.Id into cj
            from c in cj.DefaultIfEmpty()
            select new
            {
                o.Id, o.OrderDate, o.TotalAmount, o.Status,
                Customer = c != null ? c.Name : "Walk-in",
                ItemCount = o.OrderItems.Count
            };

        return q.Select(x => new OrderReportRow
        {
            Id = x.Id, OrderDate = x.OrderDate, Customer = x.Customer,
            ItemCount = x.ItemCount, Total = x.TotalAmount, Status = x.Status.ToString()
        });
    }

    private static IQueryable<OrderReportRow> OrderSorted(IQueryable<OrderReportRow> q, string sort) => sort switch
    {
        "date_asc" => q.OrderBy(x => x.OrderDate),
        "total_desc" => q.OrderByDescending(x => x.Total),
        "total" => q.OrderBy(x => x.Total),
        "customer" => q.OrderBy(x => x.Customer),
        _ => q.OrderByDescending(x => x.OrderDate).ThenByDescending(x => x.Id)
    };

    public async Task<OrderReport> GetOrderReportAsync(ReportFilter f, ReportRange range, bool isPrint)
    {
        var report = new OrderReport { Filter = f, IsPrint = isPrint, RangeLabel = range.Label, RangeError = range.Error };
        if (range.Error != null) return report;

        report.Customers = await _db.Customers.OrderBy(c => c.Name)
            .Select(c => new CustomerOption { Id = c.Id, Name = c.Name }).ToListAsync();

        var q = OrderRows(f, range);

        // Summaries over the SAME filtered set (consistent with other reports).
        var orders = OrderBase(f, range);
        var revenueQ = orders.Where(OrderMetrics.RevenueFilter);
        var pipelineQ = orders.Where(OrderMetrics.InPipelineFilter);
        report.Revenue = await revenueQ.SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;
        var completedCount = await revenueQ.CountAsync();
        report.PipelineCount = await pipelineQ.CountAsync();
        report.PipelineValue = await pipelineQ.SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;
        report.CancelledCount = await orders.CountAsync(o => o.Status == OrderStatus.Cancelled);
        report.AvgOrderValue = completedCount > 0 ? report.Revenue / completedCount : 0m;

        // Sales by recipe: non-cancelled orders in range (same rule as dashboard top recipes).
        var sellable = _db.OrderItems
            .Where(oi => oi.Order!.Status != OrderStatus.Cancelled
                      && oi.Order.OrderDate >= range.Start && oi.Order.OrderDate < range.EndExclusive);
        report.TopRecipes = await (
            from oi in sellable
            join r in _db.Recipes on oi.RecipeId equals r.Id
            group oi by new { r.Id, r.Name } into g
            orderby g.Sum(x => x.Quantity) descending
            select new RecipeSalesRow
            {
                RecipeId = g.Key.Id, Name = g.Key.Name,
                QuantitySold = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.UnitPrice * x.Quantity)
            }).Take(10).ToListAsync();

        q = OrderSorted(q, f.Sort);

        if (isPrint)
        {
            var all = await q.Take(ReportPresets.PrintRowLimit + 1).ToListAsync();
            report.PrintLimitHit = all.Count > ReportPresets.PrintRowLimit;
            report.Items = all.Take(ReportPresets.PrintRowLimit).ToList();
            report.TotalCount = all.Count;
        }
        else
        {
            var total = await q.CountAsync();
            var size = Math.Clamp(f.PageSize, 10, 100);
            report.PageSize = size;
            report.Page = Math.Max(1, f.Page);
            report.TotalPages = Math.Max(1, (int)Math.Ceiling(total / (double)size));
            report.TotalCount = total;
            report.Items = await q.Skip((report.Page - 1) * size).Take(size).ToListAsync();
        }
        return report;
    }

    public async IAsyncEnumerable<OrderReportRow> ExportOrdersAsync(ReportFilter f, ReportRange range)
    {
        var q = OrderSorted(OrderRows(f, range), f.Sort)
            .Take(ReportPresets.ExportRowLimit);
        await foreach (var x in q.AsAsyncEnumerable())
            yield return x;
    }

    // =========================================================
    // STOCK MOVEMENT REPORTS (in / out)
    // =========================================================

    private sealed class MovRow
    {
        public int Id { get; set; }
        public int IngredientId { get; set; }
        public DateTime Date { get; set; }
        public string Ingredient { get; set; } = "";
        public int CategoryId { get; set; }
        public string Category { get; set; } = "";
        public string Unit { get; set; } = "";
        public decimal Quantity { get; set; }
        public TransactionType Type { get; set; }
        public string? Reference { get; set; }
        public string? Notes { get; set; }
    }

    private IQueryable<MovRow> MovementBase(ReportFilter f, ReportRange range, bool stockIn)
    {
        var q =
            from t in _db.StockTransactions
            join i in _db.Ingredients on t.IngredientId equals i.Id
            join c in _db.Categories on i.CategoryId equals c.Id
            where t.CreatedAt >= range.Start && t.CreatedAt < range.EndExclusive
            select new MovRow
            {
                Id = t.Id, IngredientId = t.IngredientId, Date = t.CreatedAt,
                Ingredient = i.Name, CategoryId = i.CategoryId, Category = c.Name,
                Unit = i.Unit, Quantity = t.Quantity, Type = t.TransactionType,
                Reference = t.Reference, Notes = t.Notes
            };

        // Sign rules match the Inventory service movement rules.
        if (stockIn)
        {
            // Purchase(+) + Adjustment not ADJ:- (incl. ORD-*:REV restores)
            q = q.Where(x => x.Type == TransactionType.Purchase
                || (x.Type == TransactionType.Adjustment
                    && !(x.Reference != null && x.Reference.StartsWith("ADJ:-"))));
        }
        else
        {
            // Sale + Wastage (-) + Adjustment ADJ:- (-)
            q = q.Where(x => x.Type == TransactionType.Sale || x.Type == TransactionType.Wastage
                || (x.Type == TransactionType.Adjustment
                    && x.Reference != null && x.Reference.StartsWith("ADJ:-")));
        }

        if (f.IngredientId.HasValue) q = q.Where(x => x.IngredientId == f.IngredientId.Value);
        if (f.CategoryId.HasValue) q = q.Where(x => x.CategoryId == f.CategoryId.Value);

        var reasonFilter = stockIn ? f.Source : f.Reason;
        if (!string.IsNullOrWhiteSpace(reasonFilter))
        {
            var src = reasonFilter.Trim().ToLowerInvariant();
            if (stockIn)
                q = src switch
                {
                    "purchase" => q.Where(x => x.Type == TransactionType.Purchase),
                    "restore" => q.Where(x => x.Type == TransactionType.Adjustment
                        && x.Reference != null && x.Reference.StartsWith("ORD-")
                        && x.Reference.Contains(":REV")),
                    "adjustment" => q.Where(x => x.Type == TransactionType.Adjustment
                        && !(x.Reference != null && x.Reference.StartsWith("ORD-") && x.Reference.Contains(":REV"))
                        && !(x.Reference != null && x.Reference.StartsWith("ADJ:-"))),
                    _ => q
                };
            else
            {
                q = src switch
                {
                    "order" => q.Where(x => x.Type == TransactionType.Sale
                        && x.Reference != null && x.Reference.StartsWith("ORD-")
                        && !x.Reference.Contains(":REV")),
                    "manual" => q.Where(x => x.Type == TransactionType.Sale
                        && !(x.Reference != null && x.Reference.StartsWith("ORD-"))),
                    "wastage" => q.Where(x => x.Type == TransactionType.Wastage),
                    "adjustment" => q.Where(x => x.Type == TransactionType.Adjustment
                        && x.Reference != null && x.Reference.StartsWith("ADJ:-")),
                    _ => q
                };
            }
        }
        return q;
    }

    private static IQueryable<MovRow> MovementSorted(IQueryable<MovRow> q, string sort) => sort switch
    {
        "date_asc" => q.OrderBy(x => x.Date),
        "ingredient" => q.OrderBy(x => x.Ingredient),
        "qty_desc" => q.OrderByDescending(x => x.Quantity),
        _ => q.OrderByDescending(x => x.Date).ThenByDescending(x => x.Id)
    };

    /// <summary>
    /// PO-{id} references resolve to purchase lines: value = qty x that line's UnitCost.
    /// Returns null value when the reference isn't a purchase or no line matches.
    /// </summary>
    private async Task<Dictionary<string, decimal>> PurchaseUnitCostsAsync(IEnumerable<MovRow> rows)
    {
        var poIds = rows
            .Where(r => (r.Reference ?? "").StartsWith("PO-", StringComparison.OrdinalIgnoreCase))
            .Select(r => int.TryParse((r.Reference ?? "")[3..], out var id) ? id : 0)
            .Where(id => id > 0).Distinct().ToList();
        if (poIds.Count == 0) return new();

        var lines = await _db.PurchaseItems
            .Where(pi => poIds.Contains(pi.PurchaseId))
            .Select(pi => new { pi.PurchaseId, pi.IngredientId, pi.UnitCost })
            .ToListAsync();

        return lines.GroupBy(x => $"{x.PurchaseId}:{x.IngredientId}")
            .ToDictionary(g => g.Key, g => g.First().UnitCost);
    }

    private static decimal? MovementValue(MovRow r, IReadOnlyDictionary<string, decimal> costs)
    {
        var reference = r.Reference ?? "";
        if (!reference.StartsWith("PO-", StringComparison.OrdinalIgnoreCase)) return null;
        if (!int.TryParse(reference[3..], out var poId)) return null;
        return costs.TryGetValue($"{poId}:{r.IngredientId}", out var cost) ? r.Quantity * cost : null;
    }

    private async Task<StockMovementReport> MovementReportAsync(
        ReportFilter f, ReportRange range, bool isManager, bool isPrint, bool stockIn)
    {
        var report = new StockMovementReport
        {
            Filter = f, IsPrint = isPrint, RangeLabel = range.Label, RangeError = range.Error
        };
        if (range.Error != null) return report;

        report.Categories = await _db.Categories
            .OrderBy(c => c.Name).Select(c => new CategoryOption(c.Id, c.Name)).ToListAsync();
        report.Ingredients = await _db.Ingredients.Where(i => i.IsActive)
            .OrderBy(i => i.Name).Select(i => new IngredientOption
            { Id = i.Id, Name = i.Name, Unit = i.Unit, Stock = 0 }).ToListAsync();

        var q = MovementBase(f, range, stockIn);

        var stats = await q.GroupBy(_ => 1).Select(g => new
        {
            Count = g.Count(),
            Qty = g.Sum(x => (decimal?)x.Quantity) ?? 0m
        }).FirstOrDefaultAsync();
        report.MovementCount = stats?.Count ?? 0;
        report.TotalQuantity = stats?.Qty ?? 0m;

        if (!stockIn)
        {
            var wastage = await q.Where(x => x.Type == TransactionType.Wastage)
                .GroupBy(_ => 1).Select(g => new
                {
                    Count = g.Count(),
                    Qty = g.Sum(x => (decimal?)x.Quantity) ?? 0m
                }).FirstOrDefaultAsync();
            report.WastageCount = wastage?.Count ?? 0;
            report.WastageQuantity = wastage?.Qty ?? 0m;
        }

        // By-ingredient summary (unpaged, grouped in SQL).
        report.ByIngredient = await q
            .GroupBy(x => new { x.Ingredient, x.Unit })
            .Select(g => new IngredientQtyRow
            { Name = g.Key.Ingredient, Quantity = g.Sum(x => x.Quantity), Unit = g.Key.Unit })
            .OrderByDescending(x => x.Quantity).Take(20).ToListAsync();

        q = MovementSorted(q, f.Sort);

        var totalCount = await q.CountAsync();
        List<MovRow> rows;
        if (isPrint)
        {
            rows = await q.Take(ReportPresets.PrintRowLimit + 1).ToListAsync();
            report.PrintLimitHit = rows.Count > ReportPresets.PrintRowLimit;
            rows = rows.Take(ReportPresets.PrintRowLimit).ToList();
        }
        else
        {
            var size = Math.Clamp(f.PageSize, 10, 100);
            report.PageSize = size;
            report.Page = Math.Max(1, f.Page);
            report.TotalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)size));
            rows = await q.Skip((report.Page - 1) * size).Take(size).ToListAsync();
        }
        report.TotalCount = totalCount;

        // PO values: only for managers, only on stock-in (real purchase-line cost).
        // TotalValue must cover ALL filtered rows, not just the current page.
        var costs = stockIn && isManager ? await PurchaseUnitCostsAsync(rows) : new();
        decimal? totalValue = null;
        if (stockIn && isManager)
        {
            var poRows = await MovementBase(f, range, stockIn: true)
                .Where(x => x.Reference != null && x.Reference.StartsWith("PO-"))
                .ToListAsync();
            var allCosts = await PurchaseUnitCostsAsync(poRows);
            totalValue = poRows.Sum(r => MovementValue(r, allCosts) ?? 0m);
        }
        report.TotalValue = totalValue;

        report.Items = rows.Select(r => new StockMovementReportRow
        {
            Id = r.Id, Date = r.Date, Ingredient = r.Ingredient, Category = r.Category,
            Quantity = r.Quantity, Unit = r.Unit,
            Source = stockIn ? StockInSourceLabel(StockInSource(r.Type, r.Reference))
                             : StockOutReasonLabel(StockOutReason(r.Type, r.Reference)),
            Reference = r.Reference, Notes = r.Notes,
            Value = stockIn && isManager ? MovementValue(r, costs) : null
        }).ToList();
        return report;
    }

    public Task<StockMovementReport> GetStockInReportAsync(ReportFilter f, ReportRange range, bool isManager, bool isPrint)
        => MovementReportAsync(f, range, isManager, isPrint, stockIn: true);

    public Task<StockMovementReport> GetStockOutReportAsync(ReportFilter f, ReportRange range, bool isPrint)
        => MovementReportAsync(f, range, isManager: true, isPrint, stockIn: false);

    public async IAsyncEnumerable<StockMovementReportRow> ExportStockInAsync(ReportFilter f, ReportRange range, bool isManager)
    {
        var materialized = await MovementSorted(MovementBase(f, range, stockIn: true), f.Sort)
            .Take(ReportPresets.ExportRowLimit).ToListAsync();
        var costs = isManager ? await PurchaseUnitCostsAsync(materialized) : new();
        foreach (var r in materialized)
            yield return new StockMovementReportRow
            {
                Id = r.Id, Date = r.Date, Ingredient = r.Ingredient, Category = r.Category,
                Quantity = r.Quantity, Unit = r.Unit,
                Source = StockInSourceLabel(StockInSource(r.Type, r.Reference)),
                Reference = r.Reference, Notes = r.Notes,
                Value = isManager ? MovementValue(r, costs) : null
            };
    }

    public async IAsyncEnumerable<StockMovementReportRow> ExportStockOutAsync(ReportFilter f, ReportRange range)
    {
        var q = MovementSorted(MovementBase(f, range, stockIn: false), f.Sort)
            .Take(ReportPresets.ExportRowLimit);
        await foreach (var r in q.AsAsyncEnumerable())
            yield return new StockMovementReportRow
            {
                Id = r.Id, Date = r.Date, Ingredient = r.Ingredient, Category = r.Category,
                Quantity = r.Quantity, Unit = r.Unit,
                Source = StockOutReasonLabel(StockOutReason(r.Type, r.Reference)),
                Reference = r.Reference, Notes = r.Notes, Value = null
            };
    }

    // ---------- Stock movement classification (Phase 6 sign rules) ----------

    private static bool IsAdjOut(string? reference) =>
        (reference ?? "").StartsWith("ADJ:-", StringComparison.OrdinalIgnoreCase);

    private static bool IsOrderRestore(string? reference) =>
        (reference ?? "").StartsWith("ORD-", StringComparison.OrdinalIgnoreCase)
        && (reference ?? "").Contains(":REV", StringComparison.OrdinalIgnoreCase);

    private static string StockInSource(TransactionType type, string? reference) =>
        type == TransactionType.Purchase ? "purchase"
        : IsOrderRestore(reference) ? "restore"
        : "adjustment";

    private static string StockInSourceLabel(string source) => source switch
    {
        "purchase" => "Purchase",
        "restore" => "Order restore",
        "adjustment" => "Adjustment",
        _ => source
    };

    private static string StockOutReason(TransactionType type, string? reference) =>
        type == TransactionType.Sale
            ? ((reference ?? "").StartsWith("ORD-", StringComparison.OrdinalIgnoreCase)
                && !(reference ?? "").Contains(":REV", StringComparison.OrdinalIgnoreCase)
                ? "order" : "manual")
        : type == TransactionType.Wastage ? "wastage"
        : "adjustment";

    private static string StockOutReasonLabel(string reason) => reason switch
    {
        "order" => "Order usage",
        "manual" => "Manual stock out",
        "wastage" => "Wastage",
        "adjustment" => "Adjustment",
        _ => reason
    };
}
