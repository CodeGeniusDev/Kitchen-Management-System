using System.Diagnostics;
using System.Security.Claims;
using KitchenManagementSystem.Data;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Controllers;

[Authorize] // all pages require login
public class HomeController : Controller
{
    private readonly KitchenDbContext _db;
    private readonly IDashboardService _dashboard;
    private readonly ILogger<HomeController> _logger;

    public HomeController(KitchenDbContext db, IDashboardService dashboard, ILogger<HomeController> logger)
    {
        _db = db;
        _dashboard = dashboard;
        _logger = logger;
    }

    // Dashboard - every number comes from DashboardService scoped to the
    // selected range. Admin/Manager see everything; Staff gets only what
    // they are allowed to open (the service never queries hidden data).
    public async Task<IActionResult> Index(
        string range = "month", DateTime? from = null, DateTime? to = null)
    {
        var isManager = User.IsInRole("Admin") || User.IsInRole("Manager");

        DashboardViewModel vm;
        try
        {
            vm = await _dashboard.GetDashboardAsync(range, from, to, isManager);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not load dashboard data for user {UserId}.", User.FindFirstValue(ClaimTypes.NameIdentifier));
            ViewBag.DashboardError = true;
            return View(new DashboardViewModel { DateRange = range });
        }

        // Echo the resolved custom dates back so the range picker stays filled.
        if (vm.DateRange == "custom" && from.HasValue && to.HasValue)
        {
            ViewBag.CustomFrom = from.Value.ToString("yyyy-MM-dd");
            ViewBag.CustomTo = to.Value.ToString("yyyy-MM-dd");
        }

        return View(vm);
    }

    // Preserve old direct links while routing to the canonical dashboard action.
    public IActionResult Dashboard()
    {
        return RedirectToAction(nameof(Index));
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
