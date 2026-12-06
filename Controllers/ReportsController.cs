using System.Globalization;
using System.Text;
using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// Reports module. Role matrix (server-enforced on every action):
///  - Admin/Manager: all reports, print, CSV export.
///  - Staff: Inventory + Stock-In + Stock-Out only, view + print, NO export.
///  - Purchase/Order reports and ALL export endpoints are manager-only.
/// </summary>
[Authorize]
public class ReportsController : Controller
{
    private readonly IReportService _reports;

    public ReportsController(IReportService reports) => _reports = reports;

    private bool IsManager => User.IsInRole("Admin") || User.IsInRole("Manager");

    // ---------------------------------------------------------
    // Landing page - cards for the reports this user may open
    // ---------------------------------------------------------
    public IActionResult Index()
    {
        ViewBag.IsManager = IsManager;
        return View();
    }

    // ---------------------------------------------------------
    // Report pages (GET only - bookmarkable, filters in URL)
    // ---------------------------------------------------------

    public async Task<IActionResult> Inventory(
        string? search, int? categoryId, string? stockStatus, string sort = "name",
        int page = 1, int pageSize = 25, bool print = false)
    {
        var f = new ReportFilter
        {
            Search = search, CategoryId = categoryId, StockStatus = stockStatus,
            Sort = sort, Page = page, PageSize = pageSize
        };
        var vm = await _reports.GetInventoryReportAsync(f, IsManager, print);
        SetReportViewBag(f);
        return View(vm);
    }

    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> Purchases(
        string preset = "month", DateTime? from = null, DateTime? to = null,
        string? search = null, string? status = null, int? supplierId = null,
        string sort = "date_desc", int page = 1, int pageSize = 25, bool print = false)
    {
        var f = RangeFilter(preset, from, to, search, status, supplierId, null, null, null, null, null, sort, page, pageSize);
        var range = ReportPresets.Resolve(f, DateTime.Now);
        var vm = await _reports.GetPurchaseReportAsync(f, range, print);
        SetReportViewBag(f, range);
        return View(vm);
    }

    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> Orders(
        string preset = "month", DateTime? from = null, DateTime? to = null,
        string? search = null, string? status = null, int? customerId = null,
        string sort = "date_desc", int page = 1, int pageSize = 25, bool print = false)
    {
        var f = RangeFilter(preset, from, to, search, status, null, customerId, null, null, null, null, sort, page, pageSize);
        var range = ReportPresets.Resolve(f, DateTime.Now);
        var vm = await _reports.GetOrderReportAsync(f, range, print);
        SetReportViewBag(f, range);
        return View(vm);
    }

    public async Task<IActionResult> StockIn(
        string preset = "month", DateTime? from = null, DateTime? to = null,
        int? ingredientId = null, int? categoryId = null, string? source = null,
        string sort = "date_desc", int page = 1, int pageSize = 25, bool print = false)
    {
        var f = RangeFilter(preset, from, to, null, null, null, null, ingredientId, categoryId, source, null, sort, page, pageSize);
        var range = ReportPresets.Resolve(f, DateTime.Now);
        var vm = await _reports.GetStockInReportAsync(f, range, IsManager, print);
        SetReportViewBag(f, range);
        return View(vm);
    }

    public async Task<IActionResult> StockOut(
        string preset = "month", DateTime? from = null, DateTime? to = null,
        int? ingredientId = null, int? categoryId = null, string? reason = null,
        string sort = "date_desc", int page = 1, int pageSize = 25, bool print = false)
    {
        var f = RangeFilter(preset, from, to, null, null, null, null, ingredientId, categoryId, null, reason, sort, page, pageSize);
        var range = ReportPresets.Resolve(f, DateTime.Now);
        var vm = await _reports.GetStockOutReportAsync(f, range, print);
        SetReportViewBag(f, range);
        return View(vm);
    }

    // ---------------------------------------------------------
    // CSV exports - manager only (staff has no export at all)
    // ---------------------------------------------------------

    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> ExportInventory(
        string? search, int? categoryId, string? stockStatus, string sort = "name")
    {
        var f = new ReportFilter { Search = search, CategoryId = categoryId, StockStatus = stockStatus, Sort = sort };
        var rows = _reports.ExportInventoryAsync(f, isManager: true);
        return await CsvExport("inventory-report",
            new[] { "ID", "Ingredient", "Category", "Unit", "Stock", "Reorder Level", "Status", "Unit Cost", "Stock Value" },
            rows.Select(r => new[]
            {
                r.Id.ToString(), r.Name, r.Category, r.Unit,
                F(r.Stock), r.ReorderLevel.ToString("0.###", CultureInfo.InvariantCulture),
                r.Status, r.UnitCost?.ToString("0.###", CultureInfo.InvariantCulture) ?? "",
                r.StockValue?.ToString("0.###", CultureInfo.InvariantCulture) ?? ""
            }));
    }

    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> ExportPurchases(
        string preset = "month", DateTime? from = null, DateTime? to = null,
        string? search = null, string? status = null, int? supplierId = null, string sort = "date_desc")
    {
        var f = RangeFilter(preset, from, to, search, status, supplierId, null, null, null, null, null, sort, 1, 25);
        var range = ReportPresets.Resolve(f, DateTime.Now);
        if (range.Error != null) return BadRequest(range.Error);
        var rows = _reports.ExportPurchasesAsync(f, range);
        return await CsvExport($"purchases-report_{FileStamp(range)}",
            new[] { "ID", "Date", "Supplier", "Status", "Items", "Total" },
            rows.Select(r => new[]
            {
                r.Id.ToString(), r.PurchaseDate.ToString("yyyy-MM-dd"), r.Supplier,
                r.Status, r.ItemCount.ToString(), r.Total.ToString("0.00", CultureInfo.InvariantCulture)
            }));
    }

    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> ExportOrders(
        string preset = "month", DateTime? from = null, DateTime? to = null,
        string? search = null, string? status = null, int? customerId = null, string sort = "date_desc")
    {
        var f = RangeFilter(preset, from, to, search, status, null, customerId, null, null, null, null, sort, 1, 25);
        var range = ReportPresets.Resolve(f, DateTime.Now);
        if (range.Error != null) return BadRequest(range.Error);
        var rows = _reports.ExportOrdersAsync(f, range);
        return await CsvExport($"orders-report_{FileStamp(range)}",
            new[] { "ID", "Date", "Customer", "Items", "Total", "Status" },
            rows.Select(r => new[]
            {
                r.Id.ToString(), r.OrderDate.ToString("yyyy-MM-dd HH:mm"), r.Customer,
                r.ItemCount.ToString(), r.Total.ToString("0.00", CultureInfo.InvariantCulture), r.Status
            }));
    }

    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> ExportStockIn(
        string preset = "month", DateTime? from = null, DateTime? to = null,
        int? ingredientId = null, int? categoryId = null, string? source = null, string sort = "date_desc")
    {
        var f = RangeFilter(preset, from, to, null, null, null, null, ingredientId, categoryId, source, null, sort, 1, 25);
        var range = ReportPresets.Resolve(f, DateTime.Now);
        if (range.Error != null) return BadRequest(range.Error);
        var rows = _reports.ExportStockInAsync(f, range, isManager: true);
        return await CsvExport($"stock-in-report_{FileStamp(range)}",
            new[] { "ID", "Date", "Ingredient", "Category", "Qty", "Unit", "Source", "Reference", "Notes", "Value" },
            rows.Select(r => new[]
            {
                r.Id.ToString(), r.Date.ToString("yyyy-MM-dd HH:mm"), r.Ingredient, r.Category,
                r.Quantity.ToString("0.###", CultureInfo.InvariantCulture), r.Unit, r.Source,
                r.Reference ?? "", r.Notes ?? "",
                r.Value?.ToString("0.00", CultureInfo.InvariantCulture) ?? ""
            }));
    }

    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> ExportStockOut(
        string preset = "month", DateTime? from = null, DateTime? to = null,
        int? ingredientId = null, int? categoryId = null, string? reason = null, string sort = "date_desc")
    {
        var f = RangeFilter(preset, from, to, null, null, null, null, ingredientId, categoryId, null, reason, sort, 1, 25);
        var range = ReportPresets.Resolve(f, DateTime.Now);
        if (range.Error != null) return BadRequest(range.Error);
        var rows = _reports.ExportStockOutAsync(f, range);
        return await CsvExport($"stock-out-report_{FileStamp(range)}",
            new[] { "ID", "Date", "Ingredient", "Category", "Qty", "Unit", "Reason", "Reference", "Notes" },
            rows.Select(r => new[]
            {
                r.Id.ToString(), r.Date.ToString("yyyy-MM-dd HH:mm"), r.Ingredient, r.Category,
                r.Quantity.ToString("0.###", CultureInfo.InvariantCulture), r.Unit, r.Source,
                r.Reference ?? "", r.Notes ?? ""
            }));
    }

    // ---------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------

    private static ReportFilter RangeFilter(
        string preset, DateTime? from, DateTime? to,
        string? search, string? status, int? supplierId, int? customerId,
        int? ingredientId, int? categoryId, string? sourceOrReason,
        string? reason, string sort, int page, int pageSize)
    {
        var valid = new[] { "today", "week", "month", "year", "custom" };
        return new ReportFilter
        {
            Preset = valid.Contains(preset) ? preset : "month",
            From = from, To = to,
            Search = search, Status = status,
            SupplierId = supplierId, CustomerId = customerId,
            IngredientId = ingredientId, CategoryId = categoryId,
            Source = sourceOrReason, Reason = reason ?? sourceOrReason,
            Sort = sort, Page = page, PageSize = pageSize
        };
    }

    private void SetReportViewBag(ReportFilter f, ReportRange? range = null)
    {
        ViewBag.Filter = f;
        ViewBag.IsManager = IsManager;
        ViewBag.GeneratedBy = User.Identity?.Name ?? "unknown";
        ViewBag.GeneratedAt = DateTime.Now;
        if (range != null)
        {
            ViewBag.Preset = f.Preset;
            ViewBag.RangeLabel = range.Label;
            ViewBag.CustomFrom = f.From?.ToString("yyyy-MM-dd");
            ViewBag.CustomTo = f.To?.ToString("yyyy-MM-dd");
        }
    }

    private static string FileStamp(ReportRange r) =>
        $"{r.Start:yyyy-MM-dd}_to_{r.EndExclusive.AddDays(-1):yyyy-MM-dd}";

    private static string F(decimal v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>
    /// Streams a clean CSV table: UTF-8 BOM, invariant numbers, ISO dates,
    /// RFC-4180 escaping, and spreadsheet-formula injection neutralization
    /// on every text cell (=, +, -, @, tab, CR are prefixed with ').
    /// </summary>
    private async Task<IActionResult> CsvExport(
        string baseName, string[] header, IAsyncEnumerable<string[]> rows)
    {
        Response.StatusCode = 200;
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.CacheControl = "no-store";
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        Response.Headers.ContentDisposition =
            $"attachment; filename=\"{baseName}_{stamp}.csv\"";

        await using var writer = new StreamWriter(Response.Body, new UTF8Encoding(true));
        await writer.WriteLineAsync(string.Join(",", header.Select(EscapeCsv)));

        var count = 0;
        await foreach (var row in rows)
        {
            if (count >= ReportPresets.ExportRowLimit) break;
            await writer.WriteLineAsync(string.Join(",", row.Select(EscapeCsv)));
            count++;
            if (count % 500 == 0) await writer.FlushAsync();
        }
        await writer.FlushAsync();
        return new EmptyResult();
    }

    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var v = Neutralize(value);
        return v.Contains(',') || v.Contains('"') || v.Contains('\n') || v.Contains('\r')
            ? "\"" + v.Replace("\"", "\"\"") + "\""
            : v;
    }

    /// <summary>Prefix spreadsheet-formula triggers so Excel/Sheets never execute cells.</summary>
    private static string Neutralize(string v) =>
        v.Length > 0 && (v[0] is '=' or '+' or '-' or '@' || v[0] == '\t' || v[0] == '\r')
            ? "'" + v
            : v;
}
