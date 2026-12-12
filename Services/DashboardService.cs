using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Services;

/// <summary>Dashboard data. Revenue includes completed orders only; Staff never receives money values.</summary>
public class DashboardService : IDashboardService
{
    private readonly KitchenDbContext _db;
    private readonly IInventoryService _inventory;

    public DashboardService(KitchenDbContext db, IInventoryService inventory)
    {
        _db = db;
        _inventory = inventory;
    }

    private static (DateTime Start, DateTime EndExclusive, string Label, string Granularity)
        ResolveRange(string range, DateTime now)
    {
        var today = now.Date;
        switch (range)
        {
            case "day":
                return (today, today.AddDays(1), today.ToString("MMMM d, yyyy"), "hour");
            case "week":
                var daysSinceMonday = ((int)today.DayOfWeek + 6) % 7;
                var weekStart = today.AddDays(-daysSinceMonday);
                var weekEnd = weekStart.AddDays(7);
                return (weekStart, weekEnd,
                    $"Week of {weekStart:MMM d} – {weekEnd.AddDays(-1):MMM d, yyyy}", "day");
            case "year":
                var yearStart = new DateTime(today.Year, 1, 1);
                return (yearStart, yearStart.AddYears(1), $"Year {today.Year}", "month");
            case "month":
            default:
                var monthStart = new DateTime(today.Year, today.Month, 1);
                return (monthStart, monthStart.AddMonths(1), today.ToString("MMMM yyyy"), "day");
        }
    }

    public async Task<DashboardViewModel> GetDashboardAsync(string range, bool isManager)
    {
        if (range is not ("day" or "week" or "month" or "year")) range = "month";
        var (start, endExclusive, label, granularity) = ResolveRange(range, DateTime.Now);
        var vm = new DashboardViewModel
        {
            DateRange = range,
            RangeStart = start,
            RangeEnd = endExclusive.AddDays(-1),
            RangeLabel = label,
            ChartGranularity = granularity,
            IsManager = isManager
        };

        var orders = _db.Orders
            .Where(o => o.OrderDate >= start && o.OrderDate < endExclusive)
            .AsNoTracking();

        vm.TotalOrders = await orders.CountAsync();
        vm.InPipelineCount = await orders.CountAsync(OrderMetrics.InPipelineFilter);
        vm.TotalIngredients = await _db.Ingredients.CountAsync(i => i.IsActive);

        var lowStock = await _inventory.GetLowStockAsync();
        vm.LowStockTotal = lowStock.Count;
        vm.LowStockPreview = lowStock.Take(5).Select(item => new LowStockRow
        {
            Name = item.Name,
            Unit = item.Unit,
            InStock = item.Stock,
            ReorderLevel = item.ReorderLevel
        }).ToList();

        vm.RecentOrders = await (
            from o in _db.Orders.AsNoTracking()
            join c in _db.Customers.AsNoTracking() on o.CustomerId equals (int?)c.Id into customers
            from c in customers.DefaultIfEmpty()
            orderby o.OrderDate descending
            select new RecentOrderRow
            {
                Id = o.Id,
                CustomerName = c != null ? c.Name : "Walk-in",
                OrderDate = o.OrderDate,
                ItemCount = o.OrderItems.Count,
                TotalAmount = isManager ? o.TotalAmount : null,
                Status = o.Status.ToString()
            }).Take(6).ToListAsync();

        if (!isManager) return vm;

        vm.TotalRevenue = await orders.Where(OrderMetrics.RevenueFilter)
            .SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;
        vm.InPipelineValue = await orders.Where(OrderMetrics.InPipelineFilter)
            .SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;
        await BuildChartAsync(vm, start, endExclusive);
        return vm;
    }

    private async Task BuildChartAsync(DashboardViewModel vm, DateTime start, DateTime endExclusive)
    {
        var completed = await _db.Orders
            .Where(o => o.OrderDate >= start && o.OrderDate < endExclusive)
            .Where(OrderMetrics.RevenueFilter)
            .Select(o => new { o.OrderDate, o.TotalAmount })
            .AsNoTracking()
            .ToListAsync();

        if (vm.ChartGranularity == "hour")
        {
            for (var hour = 0; hour < 24; hour++)
            {
                vm.ChartLabels.Add($"{hour:00}:00");
                vm.ChartValues.Add(completed.Where(o => o.OrderDate.Hour == hour).Sum(o => o.TotalAmount));
            }
            return;
        }

        if (vm.ChartGranularity == "day")
        {
            for (var day = start.Date; day < endExclusive; day = day.AddDays(1))
            {
                vm.ChartLabels.Add(day.ToString("MMM d"));
                vm.ChartValues.Add(completed.Where(o => o.OrderDate.Date == day).Sum(o => o.TotalAmount));
            }
            return;
        }

        for (var month = new DateTime(start.Year, start.Month, 1); month < endExclusive; month = month.AddMonths(1))
        {
            var nextMonth = month.AddMonths(1);
            vm.ChartLabels.Add(month.ToString("MMM yy"));
            vm.ChartValues.Add(completed.Where(o => o.OrderDate >= month && o.OrderDate < nextMonth)
                .Sum(o => o.TotalAmount));
        }
    }
}
