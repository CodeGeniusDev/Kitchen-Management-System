using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// Inventory: stock overview, stock in/out, adjustments, low-stock list,
/// transaction history and the admin consistency check.
/// All roles can view; Admin/Manager can mutate stock.
/// EVERY stock change goes through IInventoryService (single transaction core).
/// </summary>
[Authorize]
public class InventoryController : Controller
{
    private const int PageSize = 10;
    private readonly IInventoryService _inventory;

    public InventoryController(IInventoryService inventory) => _inventory = inventory;

    private bool CanManage => User.IsInRole("Admin") || User.IsInRole("Manager");

    // ---------------------------------------------------------
    // OVERVIEW: summary cards + searchable stock table
    // ---------------------------------------------------------
    public async Task<IActionResult> Index(string? search, int? categoryId, string? stockStatus,
        string sort = "name", int page = 1)
    {
        var summary = await _inventory.GetSummaryAsync();
        var (items, total) = await _inventory.SearchStockAsync(
            search, categoryId, stockStatus, sort, page, PageSize);
        var totalPages = (int)Math.Ceiling(total / (double)PageSize);

        ViewBag.Search = search;
        ViewBag.CategoryId = categoryId;
        ViewBag.StockStatus = stockStatus;
        ViewBag.Sort = sort;
        ViewBag.Page = Math.Clamp(page, 1, Math.Max(totalPages, 1));
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = total;
        ViewBag.Summary = summary;
        ViewBag.Categories = await CategoryItems();
        return View(items);
    }

    // ---------------------------------------------------------
    // LOW STOCK: everything at/below reorder level (dashboard-consistent)
    // ---------------------------------------------------------
    public async Task<IActionResult> LowStock()
    {
        var items = await _inventory.GetLowStockAsync();
        ViewBag.DashboardLowStockTotal = items.Count;
        return View(items);
    }

    // Small read-only count for the shared sidebar on non-dashboard pages.
    [HttpGet]
    public async Task<IActionResult> LowStockCount()
    {
        var items = await _inventory.GetLowStockAsync();
        return Json(new { lowStock = items.Count });
    }

    // ---------------------------------------------------------
    // HISTORY: all stock transactions, newest first
    // ---------------------------------------------------------
    public async Task<IActionResult> History(int? ingredientId, string? type,
        DateTime? dateFrom, DateTime? dateTo, string sort = "newest", int page = 1)
    {
        var (items, total) = await _inventory.SearchTransactionsAsync(
            ingredientId, type, dateFrom, dateTo, sort, page, PageSize);
        var totalPages = (int)Math.Ceiling(total / (double)PageSize);

        ViewBag.IngredientId = ingredientId;
        ViewBag.Type = type;
        ViewBag.DateFrom = dateFrom?.ToString("yyyy-MM-dd");
        ViewBag.DateTo = dateTo?.ToString("yyyy-MM-dd");
        ViewBag.Sort = sort;
        ViewBag.Page = Math.Clamp(page, 1, Math.Max(totalPages, 1));
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = total;
        ViewBag.Ingredients = await IngredientItems();
        return View(items);
    }

    // ---------------------------------------------------------
    // CONSISTENCY (Admin only, read-only)
    // ---------------------------------------------------------
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Consistency()
    {
        var report = await _inventory.GetConsistencyReportAsync();
        ViewBag.MismatchCount = report.Count(r => !r.Matches);
        return View(report);
    }

    // ---------------------------------------------------------
    // STOCK IN
    // ---------------------------------------------------------
    [Authorize(Roles = "Admin,Manager")]
    [HttpGet]
    public async Task<IActionResult> StockIn(int? ingredientId)
    {
        await LoadIngredientDropdown(ingredientId);
        return View(new StockInFormModel());
    }

    [Authorize(Roles = "Admin,Manager")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StockIn(StockInFormModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadIngredientDropdown(model.IngredientId);
            return View(model);
        }

        var result = await _inventory.StockInAsync(
            model.IngredientId, model.Quantity, model.UnitCost,
            model.Reference, model.Notes);

        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error ?? "Could not add stock.");
            await LoadIngredientDropdown(model.IngredientId);
            return View(model);
        }

        Flash("success", $"Stock added. New stock: {result.NewStock:N2}.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // STOCK OUT
    // ---------------------------------------------------------
    [Authorize(Roles = "Admin,Manager")]
    [HttpGet]
    public async Task<IActionResult> StockOut(int? ingredientId)
    {
        await LoadIngredientDropdown(ingredientId);
        return View(new StockOutFormModel());
    }

    [Authorize(Roles = "Admin,Manager")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StockOut(StockOutFormModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadIngredientDropdown(model.IngredientId);
            return View(model);
        }

        var result = await _inventory.StockOutAsync(
            model.IngredientId, model.Quantity, model.Reason, model.Reference);

        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error ?? "Could not remove stock.");
            await LoadIngredientDropdown(model.IngredientId);
            return View(model);
        }

        Flash("success", $"Stock removed. New stock: {result.NewStock:N2}.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // ADJUSTMENT (physical count / correction)
    // ---------------------------------------------------------
    [Authorize(Roles = "Admin,Manager")]
    [HttpGet]
    public async Task<IActionResult> Adjust(int? ingredientId)
    {
        await LoadIngredientDropdown(ingredientId);
        return View(new StockAdjustFormModel());
    }

    [Authorize(Roles = "Admin,Manager")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Adjust(StockAdjustFormModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadIngredientDropdown(model.IngredientId);
            return View(model);
        }

        var result = await _inventory.AdjustAsync(
            model.IngredientId, model.CountedQuantity, model.Reason);

        if (!result.Ok)
        {
            ModelState.AddModelError(string.Empty, result.Error ?? "Could not adjust stock.");
            await LoadIngredientDropdown(model.IngredientId);
            return View(model);
        }

        Flash("success", $"Stock adjusted. New stock: {result.NewStock:N2}.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    private async Task LoadIngredientDropdown(int? selectedId)
    {
        var items = await _ingredientOptions();
        if (selectedId.HasValue)
            foreach (var item in items)
                item.Selected = item.Value == selectedId.Value.ToString();
        ViewBag.Ingredients = items;
        ViewBag.CanManage = CanManage;
    }

    private async Task<List<SelectListItem>> _ingredientOptions()
    {
        var opts = await _inventory.GetActiveIngredientsAsync();
        return opts.Select(o => new SelectListItem
        {
            Value = o.Id.ToString(),
            Text = $"{o.Name} ({o.Stock:N2} {o.Unit} in stock)"
        }).ToList();
    }

    private Task<List<SelectListItem>> IngredientItems() => _ingredientOptions();

    private async Task<List<SelectListItem>> CategoryItems()
    {
        var cats = await _inventory.GetCategoriesAsync();
        return cats.Select(c => new SelectListItem
        {
            Value = c.Id.ToString(),
            Text = c.Name
        }).ToList();
    }

    private void Flash(string type, string message)
    {
        var isHtmx = Request.Headers["HX-Request"].ToString() == "true";
        if (isHtmx)
        {
            var payload = System.Text.Json.JsonSerializer.Serialize(
                new { showToast = new { type, msg = message } });
            Response.Headers["HX-Trigger"] = payload;
        }
        else
        {
            TempData[type == "success" ? "Success" : "Error"] = message;
        }
    }
}
