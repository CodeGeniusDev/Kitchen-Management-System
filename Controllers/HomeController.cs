using System.Diagnostics;
using System.Security.Claims;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Controllers;

/// <summary>Serves the role-aware dashboard and the shared error page.</summary>
[Authorize] // all pages require login
public class HomeController : Controller
{
    private readonly IDashboardService _dashboard;
    private readonly ILogger<HomeController> _logger;

    public HomeController(IDashboardService dashboard, ILogger<HomeController> logger)
    {
        _dashboard = dashboard;
        _logger = logger;
    }

    // Dashboard - every number comes from DashboardService scoped to the
    // selected range. Admin/Manager see everything; Staff gets only what
    // they are allowed to open (the service never queries hidden data).
    public async Task<IActionResult> Index(string range = "month")
    {
        var isManager = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Manager);

        DashboardViewModel vm;
        try
        {
            vm = await _dashboard.GetDashboardAsync(range, isManager);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not load dashboard data for user {UserId}.", User.FindFirstValue(ClaimTypes.NameIdentifier));
            ViewBag.DashboardError = true;
            return View(new DashboardViewModel { DateRange = range });
        }

        return View(vm);
    }

    // Preserve old direct links while routing to the canonical dashboard action.
    public IActionResult Dashboard()
    {
        return RedirectToAction(nameof(Index));
    }

    [AllowAnonymous]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
