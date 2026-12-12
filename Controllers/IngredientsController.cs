using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// CRUD operations for the Ingredients module.
/// All data comes from the real MySQL database via EF Core - no mock data.
/// Any authenticated user can view; only Admin/Manager can modify.
/// Business logic lives in IIngredientService.
/// </summary>
[Authorize]
public class IngredientsController : Controller
{
    private const int PageSize = 10;
    private readonly IIngredientService _ingredients;

    public IngredientsController(IIngredientService ingredients) => _ingredients = ingredients;

    // ---------------------------------------------------------
    // LIST: search + category + stock-status filters, sort, pagination
    // ---------------------------------------------------------
    public async Task<IActionResult> Index(
        string? search, int? categoryId, string? stockStatus, string sort = "name", int page = 1)
    {
        var (items, total) = await _ingredients.SearchAsync(
            search, categoryId, stockStatus, sort, page, PageSize);
        var totalPages = (int)Math.Ceiling(total / (double)PageSize);
        page = Math.Clamp(page, 1, Math.Max(totalPages, 1));

        ViewBag.Search = search;
        ViewBag.CategoryId = categoryId;
        ViewBag.StockStatus = stockStatus;
        ViewBag.Sort = sort;
        ViewBag.Page = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = total;

        await LoadCategoryDropdown(categoryId);
        return View(items);
    }

    // ---------------------------------------------------------
    // DETAILS: info + stock + usage (recipes)
    // ---------------------------------------------------------
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var details = await _ingredients.GetDetailsAsync(id.Value);
        return details == null ? NotFound() : View(details);
    }

    // ---------------------------------------------------------
    // CREATE
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadCategoryDropdown();
        return View(new IngredientFormViewModel { IsActive = true });
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(IngredientFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadCategoryDropdown(model.CategoryId);
            return View(model);
        }

        var (ok, error) = await _ingredients.CreateAsync(model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not create ingredient.");
            await LoadCategoryDropdown(model.CategoryId);
            return View(model);
        }

        Flash("success", $"Ingredient '{model.Name.Trim()}' created successfully.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // EDIT
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var ingredient = await _ingredients.GetByIdAsync(id.Value);
        if (ingredient == null) return NotFound();

        var model = new IngredientFormViewModel
        {
            Id = ingredient.Id,
            Name = ingredient.Name,
            CategoryId = ingredient.CategoryId,
            Unit = ingredient.Unit,
            CostPerUnit = ingredient.CostPerUnit,
            ReorderLevel = ingredient.ReorderLevel,
            IsActive = ingredient.IsActive
        };

        await LoadCategoryDropdown(model.CategoryId);
        return View(model);
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(IngredientFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadCategoryDropdown(model.CategoryId);
            return View(model);
        }

        var (ok, error) = await _ingredients.UpdateAsync(model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not update ingredient.");
            await LoadCategoryDropdown(model.CategoryId);
            return View(model);
        }

        Flash("success", $"Ingredient '{model.Name.Trim()}' updated successfully.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // DELETE (confirmation page -> POST; blocked while referenced)
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var ingredient = await _ingredients.GetByIdAsync(id.Value);
        if (ingredient == null) return NotFound();

        ViewBag.Usage = await _ingredients.GetUsageAsync(id.Value);
        return View(ingredient);
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var (ok, error, usage) = await _ingredients.DeleteAsync(id);
        Flash(ok ? "success" : "error",
             ok ? "Ingredient deleted successfully."
                : error ?? "Could not delete ingredient.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // Flash message helper: TempData for full-page loads,
    // HX-Trigger header for HTMX partial navigation (toasts).
    // ---------------------------------------------------------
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

    // ---------------------------------------------------------
    // Helper: populate the Category dropdown
    // ---------------------------------------------------------
    private async Task LoadCategoryDropdown(int? selectedId = null)
    {
        var options = await _ingredients.GetCategoryOptionsAsync();
        ViewBag.Categories = options
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.Name,
                Selected = c.Id == selectedId
            })
            .ToList();
    }
}
