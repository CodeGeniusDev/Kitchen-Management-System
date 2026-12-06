using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Dashboard aggregates - every number is a real DB query scoped to the
/// selected range. Role-aware: isManager=false skips ALL money/spending
/// queries (revenue, purchases, suppliers, customers, top lists, chart).
///
/// REVENUE RULE (OrderMetrics): Completed orders only. Pending+Preparing =
/// in-pipeline (count always, value only for managers). Cancelled = never.
///
/// Purchase spending uses LINE-BASED totals (SUM(qty*unitCost)) because the
/// sample purchase 1 stored total (5400) differs from its lines (18500).
/// </summary>
public class DashboardService : IDashboardService
{
    private readonly KitchenDbContext _db;
    private readonly IInventoryService _inventory;

    public DashboardService(KitchenDbContext db, IInventoryService inventory)
    {
        _db = db;
        _inventory = inventory;
    }

    // ---------------------------------------------------------
    // Range resolution
    // ---------------------------------------------------------

    private static (DateTime Start, DateTime End, DateTime? PrevStart, DateTime? PrevEnd, string Label, string Granularity)
        ResolveRange(string range, DateTime? from, DateTime? to, DateTime now)
    {
        var today = now.Date;
        switch (range)
        {
            case "day":
                return (today, today.AddDays(1).AddTicks(-1), today.AddDays(-1), today.AddTicks(-1),
                    today.ToString("MMMM d, yyyy"), "hour");
            case "week":
                // ISO week: Monday is the first day.
                var dow = ((int)today.DayOfWeek + 6) % 7; // Mon=0
                var ws = today.AddDays(-dow);
                var we = ws.AddDays(7);
                return (ws, we.AddTicks(-1), ws.AddDays(-7), we.AddTicks(-1),
                    $"Week of {ws:MMM d} – {we.AddDays(-1):MMM d, yyyy}", "day");
            case "year":
                var ys = new DateTime(today.Year, 1, 1);
                var ye = new DateTime(today.Year + 1, 1, 1);
                return (ys, ye.AddTicks(-1), ys.AddYears(-1), ye.AddYears(-1).AddTicks(-1),
                    $"Year {today.Year}", "month");
            case "custom" when from.HasValue && to.HasValue && to.Value.Date >= from.Value.Date
                            && (to.Value.Date - from.Value.Date).TotalDays <= 1826:
                var cs = from.Value.Date;
                var ce = to.Value.Date.AddDays(1);
                var span = ce - cs;
                // Previous period = same-length window ending the day before start.
                var pe = cs.AddTicks(-1);
                var ps = pe - span + TimeSpan.FromTicks(1);
                return (cs, ce.AddTicks(-1), ps, pe,
                    $"{cs:MMM d, yyyy} – {to.Value.Date:MMM d, yyyy}",
                    span.TotalDays > 62 ? "month" : "day");
            case "month":
            default:
                var ms = new DateTime(today.Year, today.Month, 1);
                var me = ms.AddMonths(1);
                return (ms, me.AddTicks(-1), ms.AddMonths(-1), me.AddMonths(-1).AddTicks(-1),
                    today.ToString("MMMM yyyy"), "day");
        }
    }

    // ---------------------------------------------------------
    // Main entry
    // ---------------------------------------------------------

    public async Task<DashboardViewModel> GetDashboardAsync(string range, DateTime? from, DateTime? to, bool isManager)
    {
        var now = DateTime.Now;
        var (start, end, prevStart, prevEnd, label, granularity) =
            ResolveRange(range, from, to, now);
        var endExclusive = end.AddTicks(1);

        var vm = new DashboardViewModel
        {
            DateRange = range,
            RangeStart = start,
            RangeEnd = end,
            PrevStart = prevStart,
            PrevEnd = prevEnd,
            RangeLabel = label,
            ChartGranularity = granularity,
            IsManager = isManager
        };

        var ordersInRange = _db.Orders
            .Where(o => o.OrderDate >= start && o.OrderDate < endExclusive)
            .AsNoTracking();

        // ---- Order counts by status (everyone) ----
        var statusCounts = await ordersInRange
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Pending = g.Count(o => o.Status == OrderStatus.Pending),
                Preparing = g.Count(o => o.Status == OrderStatus.Preparing),
                Completed = g.Count(o => o.Status == OrderStatus.Completed),
                Cancelled = g.Count(o => o.Status == OrderStatus.Cancelled),
                Total = g.Count(),
                PipelineCount = g.Count(o => o.Status == OrderStatus.Pending || o.Status == OrderStatus.Preparing)
            }).FirstOrDefaultAsync();

        vm.PendingOrders = statusCounts?.Pending ?? 0;
        vm.PreparingOrders = statusCounts?.Preparing ?? 0;
        vm.CompletedOrders = statusCounts?.Completed ?? 0;
        vm.CancelledOrders = statusCounts?.Cancelled ?? 0;
        vm.TotalOrders = statusCounts?.Total ?? 0;
        vm.InPipelineCount = statusCounts?.PipelineCount ?? 0;

        // ---- Ingredients + low stock (everyone) ----
        vm.TotalIngredients = await _db.Ingredients.CountAsync(i => i.IsActive);
        var lowStock = await _inventory.GetLowStockAsync();
        vm.LowStockTotal = lowStock.Count;
        vm.LowStockPreview = lowStock.Take(5).Select(l => new LowStockRow
        {
            Name = l.Name, Unit = l.Unit, InStock = l.Stock, ReorderLevel = l.ReorderLevel
        }).ToList();

        var outCount = await _db.Ingredients
            .Where(i => i.IsActive)
            .CountAsync(i => (i.Inventories.Sum(inv => (decimal?)inv.QuantityInStock) ?? 0m) <= 0);
        vm.OutOfStockTotal = outCount;

        // ---- Calendar dots: ALL order dates ever (calendar navigates months freely) ----
        vm.OrderDates = await _db.Orders
            .Select(o => o.OrderDate.ToString("yyyy-MM-dd"))
            .Distinct().ToListAsync();

        // ---- Recent orders (everyone) ----
        vm.RecentOrders = await (
            from o in _db.Orders
            join c in _db.Customers on o.CustomerId equals (int?)c.Id into cj
            from c in cj.DefaultIfEmpty()
            orderby o.OrderDate descending
            select new RecentOrderRow
            {
                Id = o.Id,
                CustomerName = c != null ? c.Name : "Walk-in",
                OrderDate = o.OrderDate,
                ItemCount = o.OrderItems.Count,
                TotalAmount = o.TotalAmount,
                Status = o.Status.ToString()
            }).Take(6).ToListAsync();

        if (!isManager)
            return vm; // Staff: no money queries at all

        // ================= MANAGER+ ONLY BELOW =================

        // ---- Recent stock movements (manager+ only) ----
        vm.RecentMovements = await (
            from t in _db.StockTransactions
            join i in _db.Ingredients on t.IngredientId equals i.Id
            orderby t.CreatedAt descending
            select new StockMovementRow
            {
                IngredientName = i.Name,
                Type = t.TransactionType.ToString(),
                Quantity = t.Quantity,
                Reference = t.Reference,
                CreatedAt = t.CreatedAt
            }).Take(5).ToListAsync();

        // ---- Revenue (Completed only) + previous-period delta ----
        vm.TotalRevenue = await ordersInRange
            .Where(OrderMetrics.RevenueFilter)
            .SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;

        if (prevStart.HasValue && prevEnd.HasValue)
        {
            vm.PrevRevenue = await _db.Orders
                .Where(o => o.OrderDate >= prevStart.Value && o.OrderDate <= prevEnd.Value)
                .Where(OrderMetrics.RevenueFilter)
                .SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;
            if (vm.PrevRevenue > 0)
                vm.RevenueDeltaPct = (int)Math.Round(
                    (double)(vm.TotalRevenue - vm.PrevRevenue) / (double)vm.PrevRevenue.Value * 100);
        }

        vm.InPipelineValue = await ordersInRange
            .Where(OrderMetrics.InPipelineFilter)
            .SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;

        // ---- Average order value (Completed only) ----
        vm.AvgOrderValue = vm.CompletedOrders > 0
            ? vm.TotalRevenue / vm.CompletedOrders : 0m;

        // ---- Chart: revenue per bucket (Completed only) ----
        await BuildChartAsync(vm, start, endExclusive, granularity);

        // ---- Top recipes by qty & revenue (non-cancelled orders in range) ----
        var sellable = _db.OrderItems
            .Where(oi => oi.Order!.Status != OrderStatus.Cancelled
                      && oi.Order.OrderDate >= start && oi.Order.OrderDate < endExclusive);

        vm.TopRecipesByQty = await (
            from oi in sellable
            join r in _db.Recipes on oi.RecipeId equals r.Id
            group oi by new { r.Id, r.Name } into g
            orderby g.Sum(x => x.Quantity) descending
            select new TopRecipeRow
            {
                RecipeId = g.Key.Id,
                Name = g.Key.Name,
                QuantitySold = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.UnitPrice * x.Quantity)
            }).Take(5).ToListAsync();

        vm.TopRecipesByRevenue = vm.TopRecipesByQty
            .OrderByDescending(r => r.Revenue).Take(5).ToList();

        // ---- Stock value (stock x cost) ----
        vm.TotalStockValue = await _db.Ingredients
            .Where(i => i.IsActive)
            .SumAsync(i => (decimal?)((i.Inventories.Sum(inv => (decimal?)inv.QuantityInStock) ?? 0m) * i.CostPerUnit)) ?? 0m;

        // ---- Purchases ----
        var purchasesInRange = _db.Purchases
            .Where(p => p.PurchaseDate >= start && p.PurchaseDate < endExclusive)
            .AsNoTracking();

        vm.PurchasesAwaitingCount = await _db.Purchases.CountAsync(p => p.Status == PurchaseStatus.Ordered);
        // Awaiting value = line-based too (consistency with received).
        vm.PurchasesAwaitingValue = await LineBasedPurchaseTotalAsync(
            _db.PurchaseItems.Where(pi => pi.Purchase!.Status == PurchaseStatus.Ordered));

        vm.PurchasesReceivedCount = await purchasesInRange.CountAsync(p => p.Status == PurchaseStatus.Received);
        vm.PurchasesReceivedSpent = await LineBasedPurchaseTotalAsync(
            _db.PurchaseItems.Where(pi => pi.Purchase!.Status == PurchaseStatus.Received
                                       && pi.Purchase.PurchaseDate >= start
                                       && pi.Purchase.PurchaseDate < endExclusive));

        vm.ActiveSuppliers = await _db.Suppliers.CountAsync(s => s.IsActive);

        // Top 3 suppliers by Received spending in range (line-based).
        vm.TopSuppliers = await (
            from pi in _db.PurchaseItems
            join p in _db.Purchases on pi.PurchaseId equals p.Id
            join s in _db.Suppliers on p.SupplierId equals s.Id
            where p.Status == PurchaseStatus.Received
               && p.PurchaseDate >= start && p.PurchaseDate < endExclusive
            group pi by new { s.Id, s.Name } into g
            select new SupplierSpendRow
            {
                SupplierId = g.Key.Id,
                Name = g.Key.Name,
                PurchaseCount = g.Select(x => x.PurchaseId).Distinct().Count(),
                Spent = g.Sum(x => x.Quantity * x.UnitCost)
            }).OrderByDescending(x => x.Spent).Take(3).ToListAsync();

        // ---- Customers ----
        vm.TotalCustomers = await _db.Customers.CountAsync();
        vm.CustomersWithOrders = await _db.Customers
            .CountAsync(c => _db.Orders.Any(o => o.CustomerId == c.Id
                && o.OrderDate >= start && o.OrderDate < endExclusive));

        // Top 3 customers by COMPLETED spending in range.
        vm.TopCustomers = await (
            from o in _db.Orders
            join c in _db.Customers on o.CustomerId equals c.Id
            where o.Status == OrderStatus.Completed
               && o.OrderDate >= start && o.OrderDate < endExclusive
            group o by new { c.Id, c.Name } into g
            select new CustomerSpendRow
            {
                CustomerId = g.Key.Id,
                Name = g.Key.Name,
                OrderCount = g.Count(),
                Spent = g.Sum(x => x.TotalAmount)
            }).OrderByDescending(x => x.Spent).Take(3).ToListAsync();

        return vm;
    }

    // ---------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------

    /// <summary>SUM(quantity*unitCost) over a PurchaseItems query (line-based).</summary>
    private async Task<decimal> LineBasedPurchaseTotalAsync(IQueryable<PurchaseItem> items) =>
        await items.SumAsync(pi => (decimal?)(pi.Quantity * pi.UnitCost)) ?? 0m;

    /// <summary>
    /// Chart buckets: hour (Day), day (Week/Month), month (Year/long custom).
    /// Revenue = Completed orders only. Empty buckets = 0 (rendered as dim).
    /// </summary>
    private async Task BuildChartAsync(DashboardViewModel vm, DateTime start, DateTime endExclusive, string granularity)
    {
        var completed = await _db.Orders
            .Where(o => o.OrderDate >= start && o.OrderDate < endExclusive)
            .Where(OrderMetrics.RevenueFilter)
            .Select(o => new { o.OrderDate, o.TotalAmount })
            .ToListAsync();

        if (granularity == "hour")
        {
            for (var h = 0; h < 24; h++)
            {
                vm.ChartLabels.Add($"{h:00}:00");
                vm.ChartValues.Add(completed
                    .Where(x => x.OrderDate.Hour == h)
                    .Sum(x => (decimal?)x.TotalAmount));
            }
            return;
        }

        if (granularity == "day")
        {
            for (var d = start.Date; d < endExclusive; d = d.AddDays(1))
            {
                vm.ChartLabels.Add(d.ToString("MMM d"));
                vm.ChartValues.Add(completed
                    .Where(x => x.OrderDate.Date == d)
                    .Sum(x => (decimal?)x.TotalAmount));
            }
            return;
        }

        // month buckets
        var m = new DateTime(start.Year, start.Month, 1);
        var last = endExclusive.AddTicks(-1);
        while (m <= last)
        {
            var mEnd = m.AddMonths(1);
            vm.ChartLabels.Add(m.ToString("MMM yy"));
            vm.ChartValues.Add(completed
                .Where(x => x.OrderDate >= m && x.OrderDate < mEnd)
                .Sum(x => (decimal?)x.TotalAmount));
            m = mEnd;
        }
    }
}
