using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.Controllers;

/// <summary>Read-only reports. Admin and Manager can open all reports; Staff can open Inventory only.</summary>
[Authorize]
public class ReportsController : Controller
{
    private readonly IReportService _reports;

    public ReportsController(IReportService reports) => _reports = reports;

    private bool IsManager => User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Manager);

    public IActionResult Index()
    {
        ViewBag.IsManager = IsManager;
        return View();
    }

    public async Task<IActionResult> Inventory(
        string? search, int? categoryId, string? stockStatus, string sort = "name",
        int page = 1, int pageSize = 25, bool print = false)
    {
        var filter = new ReportFilter
        {
            Search = search,
            CategoryId = categoryId,
            StockStatus = stockStatus,
            Sort = sort,
            Page = page,
            PageSize = pageSize
        };
        var report = await _reports.GetInventoryReportAsync(filter, IsManager, print);
        SetReportViewBag(filter);
        return View(report);
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    public async Task<IActionResult> Purchases(
        string preset = "month", DateTime? from = null, DateTime? to = null,
        string? search = null, string? status = null, int? supplierId = null,
        string sort = "date_desc", int page = 1, int pageSize = 25, bool print = false)
    {
        var filter = RangeFilter(preset, from, to, search, status, supplierId, null, sort, page, pageSize);
        var range = ReportPresets.Resolve(filter, DateTime.Now);
        var report = await _reports.GetPurchaseReportAsync(filter, range, print);
        SetReportViewBag(filter, range);
        return View(report);
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    public async Task<IActionResult> Orders(
        string preset = "month", DateTime? from = null, DateTime? to = null,
        string? search = null, string? status = null, int? customerId = null,
        string sort = "date_desc", int page = 1, int pageSize = 25, bool print = false)
    {
        var filter = RangeFilter(preset, from, to, search, status, null, customerId, sort, page, pageSize);
        var range = ReportPresets.Resolve(filter, DateTime.Now);
        var report = await _reports.GetOrderReportAsync(filter, range, print);
        SetReportViewBag(filter, range);
        return View(report);
    }

    private static ReportFilter RangeFilter(
        string preset, DateTime? from, DateTime? to,
        string? search, string? status, int? supplierId, int? customerId,
        string sort, int page, int pageSize)
    {
        var valid = new[] { "today", "week", "month", "year", "custom" };
        return new ReportFilter
        {
            Preset = valid.Contains(preset) ? preset : "month",
            From = from,
            To = to,
            Search = search,
            Status = status,
            SupplierId = supplierId,
            CustomerId = customerId,
            Sort = sort,
            Page = page,
            PageSize = pageSize
        };
    }

    private void SetReportViewBag(ReportFilter filter, ReportRange? range = null)
    {
        ViewBag.Filter = filter;
        ViewBag.IsManager = IsManager;
        ViewBag.GeneratedBy = User.Identity?.Name ?? "unknown";
        ViewBag.GeneratedAt = DateTime.Now;
        if (range != null)
        {
            ViewBag.Preset = filter.Preset;
            ViewBag.RangeLabel = range.Label;
            ViewBag.CustomFrom = filter.From?.ToString("yyyy-MM-dd");
            ViewBag.CustomTo = filter.To?.ToString("yyyy-MM-dd");
        }
    }
}
