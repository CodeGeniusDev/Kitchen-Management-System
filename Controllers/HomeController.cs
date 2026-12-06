using System.Diagnostics;
using System.Security.Claims;
using KitchenManagementSystem.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Controllers;

[Authorize] // all pages require login
public class HomeController : Controller
{
    private readonly KitchenDbContext _db;

    public HomeController(KitchenDbContext db)
    {
        _db = db;
    }

    // Dashboard - real data from MySQL where the schema supports it.
    // If the database is unreachable the page still renders with zeros
    // instead of crashing (useful during early development).
    public async Task<IActionResult> Index(string range = "month")
    {
        var vm = new DashboardViewModel { DateRange = range };

        try
        {
            // ---- Date filter for revenue / order count ----
            var now = DateTime.UtcNow;
            var start = range switch
            {
                "day" => now.Date,
                "week" => now.Date.AddDays(-6),
                "year" => new DateTime(now.Year, 1, 1),
                _ => new DateTime(now.Year, now.Month, 1) // "month" default
            };

            var filteredOrders = _db.Orders.Where(o => o.OrderDate >= start);

            // Revenue excludes cancelled orders (same rule as Orders page).
            vm.TotalRevenue = await filteredOrders
                .Where(o => o.Status != OrderStatus.Cancelled)
                .SumAsync(o => o.TotalAmount);
            vm.TotalOrders = await filteredOrders.CountAsync();
            vm.TotalIngredients = await _db.Ingredients.CountAsync(i => i.IsActive);

            // Low stock: active ingredients whose total stock <= reorder level
            vm.LowStockPreview = await _db.Ingredients
                .Where(i => i.IsActive)
                .Select(i => new
                {
                    i.Name,
                    i.Unit,
                    i.ReorderLevel,
                    // COALESCE: ingredients with no inventory row count as stock 0
                    InStock = i.Inventories.Sum(inv => (decimal?)inv.QuantityInStock) ?? 0m
                })
                .Where(x => x.InStock <= x.ReorderLevel)
                .OrderBy(x => x.InStock - x.ReorderLevel)
                .Take(5)
                .Select(x => new LowStockRow
                {
                    Name = x.Name,
                    Unit = x.Unit,
                    InStock = x.InStock,
                    ReorderLevel = x.ReorderLevel
                })
                .ToListAsync();

            // ---- Chart: last 6 months of order totals ----
            var sixMonthsAgo = new DateTime(now.Year, now.Month, 1).AddMonths(-5);
            var monthly = await _db.Orders
                .Where(o => o.OrderDate >= sixMonthsAgo && o.Status != OrderStatus.Cancelled)
                .GroupBy(o => new { o.OrderDate.Year, o.OrderDate.Month })
                .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(o => o.TotalAmount) })
                .ToListAsync();

            for (var m = sixMonthsAgo; m <= now; m = m.AddMonths(1))
            {
                vm.ChartLabels.Add(m.ToString("MMM"));
                vm.ChartValues.Add(monthly
                    .Where(x => x.Year == m.Year && x.Month == m.Month)
                    .Sum(x => x.Total));
            }

            // ---- Recent orders (latest 6) ----
            vm.RecentOrders = await _db.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .Take(6)
                .Select(o => new RecentOrderRow
                {
                    Id = o.Id,
                    CustomerName = o.Customer != null ? o.Customer.Name : "Walk-in",
                    OrderDate = o.OrderDate,
                    ItemCount = o.OrderItems.Count,
                    TotalAmount = o.TotalAmount,
                    Status = o.Status.ToString()
                })
                .ToListAsync();

            // ---- Calendar dots: all order dates ----
            vm.OrderDates = await _db.Orders
                .Select(o => o.OrderDate.ToString("yyyy-MM-dd"))
                .Distinct()
                .ToListAsync();
        }
        catch (Exception)
        {
            // DB unavailable - render page with empty data.
        }

        // Low stock TOTAL count (independent of the top-5 preview list)
        try
        {
            vm.LowStockTotal = await _db.Ingredients
                .Where(i => i.IsActive)
                .CountAsync(i => (i.Inventories.Sum(inv => (decimal?)inv.QuantityInStock) ?? 0m) <= i.ReorderLevel);
        }
        catch (Exception) { vm.LowStockTotal = 0; }

        return View(vm);
    }

    // Alias kept for future DashboardController split, or direct /Home/Dashboard URL
    public IActionResult Dashboard()
    {
        return View("Index");
    }

    /// <summary>
    /// Temporary informational page for modules that are not built yet.
    /// Keeps navigation honest - no fake pages, no redirects to unrelated routes.
    /// </summary>
    public IActionResult ComingSoon(string module = "This module")
    {
        ViewBag.Module = module;
        return View();
    }

    /// <summary>
    /// Temporary database connectivity check (development only).
    /// Restricted to Admin role.
    /// </summary>
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DbCheck()
    {
        try
        {
            if (!await _db.Database.CanConnectAsync())
            {
                return Content("Database: UNREACHABLE");
            }

            var users = await _db.Users.CountAsync();
            var ingredients = await _db.Ingredients.CountAsync();
            var categories = await _db.Categories.CountAsync();
            var recipes = await _db.Recipes.CountAsync();

            // Proves FK relationships load correctly (Ingredient -> Category)
            var sample = await _db.Ingredients
                .Include(i => i.Category)
                .OrderBy(i => i.Id)
                .Select(i => i.Name + " (" + i.Category!.Name + ")")
                .FirstOrDefaultAsync();

            return Content(
                "Database: OK\n" +
                $"Users: {users}, Categories: {categories}, Ingredients: {ingredients}, Recipes: {recipes}\n" +
                $"Sample mapping: {sample}");
        }
        catch (Exception)
        {
            // Never leak exception details (may contain connection info) to the client.
            return Content("Database: ERROR (check server logs)");
        }
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
