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
            Received = g.Where(x => x.Status == PurchaseStatus.Received.ToString()).Sum(x => (decimal?)x.Total) ?? 0m,
            Awaiting = g.Where(x => x.Status == PurchaseStatus.Ordered.ToString()).Sum(x => (decimal?)x.Total) ?? 0m,
            Cancelled = g.Count(x => x.Status == PurchaseStatus.Cancelled.ToString())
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

}
