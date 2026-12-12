using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// CRUD for ingredient Categories. All roles can view;
/// only Admin/Manager can create, edit or delete.
/// Delete is blocked by the service while ingredients reference the category.
/// </summary>
[Authorize]
public class CategoriesController : Controller
{
    private const int PageSize = 10;
    private readonly ICategoryService _categories;

    public CategoriesController(ICategoryService categories) => _categories = categories;

    // ---------------------------------------------------------
    // LIST: search + sort + pagination + real ingredient counts
    // ---------------------------------------------------------
    public async Task<IActionResult> Index(string? search, string sort = "name", int page = 1)
    {
        var (items, total) = await _categories.SearchAsync(search, sort, page, PageSize);
        var totalPages = (int)Math.Ceiling(total / (double)PageSize);

        ViewBag.Search = search;
        ViewBag.Sort = sort;
        ViewBag.Page = Math.Clamp(page, 1, Math.Max(totalPages, 1));
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = total;
        return View(items);
    }

    // ---------------------------------------------------------
    // DETAILS: category info + its ingredients
    // ---------------------------------------------------------
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var category = await _categories.GetWithIngredientsAsync(id.Value);
        if (category == null) return NotFound();
        return View(category);
    }

    // ---------------------------------------------------------
    // CREATE
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public IActionResult Create() => View("Form", new CategoryFormModel());

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CategoryFormModel model)
    {
        if (!ModelState.IsValid) return View("Form", model);

        var (ok, error) = await _categories.CreateAsync(model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not create category.");
            return View("Form", model);
        }

        Flash("success", $"Category '{model.Name.Trim()}' created successfully.");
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
        var category = await _categories.GetByIdAsync(id.Value);
        if (category == null) return NotFound();

        return View("Form", new CategoryFormModel
        {
            Id = category.Id,
            Name = category.Name,
            Description = category.Description
        });
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CategoryFormModel model)
    {
        if (id != model.Id) return NotFound();
        if (!ModelState.IsValid) return View("Form", model);

        var (ok, error) = await _categories.UpdateAsync(id, model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not update category.");
            return View("Form", model);
        }

        Flash("success", $"Category '{model.Name.Trim()}' updated successfully.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // DELETE: confirmation page -> POST -> service blocks if in use
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var category = await _categories.GetByIdAsync(id.Value);
        if (category == null) return NotFound();

        ViewBag.IngredientCount = await _categories.CountIngredientsAsync(id.Value);
        return View(category);
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var (ok, error) = await _categories.DeleteAsync(id);
        Flash(ok ? "success" : "error",
             ok ? "Category deleted successfully."
                : error ?? "Could not delete category.");
        return RedirectToAction(nameof(Index));
    }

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
}
