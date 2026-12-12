using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// Recipes CRUD. All roles can view; Admin/Manager can create/edit/delete.
/// Cost is ALWAYS recalculated server-side from Ingredients.CostPerUnit.
/// </summary>
[Authorize]
public class RecipesController : Controller
{
    private const int PageSize = 10;
    private readonly IRecipeService _recipes;

    public RecipesController(IRecipeService recipes) => _recipes = recipes;

    private bool CanManage => User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Manager);

    // ---------------------------------------------------------
    // LIST
    // ---------------------------------------------------------
    public async Task<IActionResult> Index(string? search, string? status,
        string sort = "name", int page = 1)
    {
        var (items, total) = await _recipes.SearchAsync(search, status, sort, page, PageSize);
        var totalPages = (int)Math.Ceiling(total / (double)PageSize);

        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.Sort = sort;
        ViewBag.Page = Math.Clamp(page, 1, Math.Max(totalPages, 1));
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = total;
        return View(items);
    }

    // ---------------------------------------------------------
    // DETAILS
    // ---------------------------------------------------------
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var details = await _recipes.GetDetailsAsync(id.Value);
        if (details == null) return NotFound();
        ViewBag.CanManage = CanManage;
        return View(details);
    }

    // ---------------------------------------------------------
    // CREATE
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadIngredientPicks(null);
        return View("Form", new RecipeFormModel { IsActive = true, ServingSize = 1m });
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RecipeFormModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadIngredientPicks(null);
            return View("Form", model);
        }

        var (ok, error, recipeId) = await _recipes.CreateAsync(model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not create recipe.");
            await LoadIngredientPicks(null);
            return View("Form", model);
        }

        Flash("success", $"Recipe '{model.Name.Trim()}' created successfully.");
        return RedirectToAction(nameof(Details), new { id = recipeId });
    }

    // ---------------------------------------------------------
    // EDIT
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var recipe = await _recipes.GetByIdAsync(id.Value);
        if (recipe == null) return NotFound();

        var lines = await _recipes.GetLinesAsync(id.Value);
        await LoadIngredientPicks(id.Value);

        return View("Form", new RecipeFormModel
        {
            Id = recipe.Id,
            Name = recipe.Name,
            Description = recipe.Description,
            PreparationTimeMinutes = recipe.PreparationTimeMinutes,
            ServingSize = recipe.ServingSize,
            SellingPrice = recipe.SellingPrice,
            IsActive = recipe.IsActive,
            Lines = lines.Select(l => new RecipeLineInput
            {
                IngredientId = l.IngredientId,
                Quantity = l.Quantity
            }).ToList()
        });
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, RecipeFormModel model)
    {
        if (id != model.Id) return NotFound();
        if (!ModelState.IsValid)
        {
            await LoadIngredientPicks(id);
            return View("Form", model);
        }

        var (ok, error) = await _recipes.UpdateAsync(id, model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not update recipe.");
            await LoadIngredientPicks(id);
            return View("Form", model);
        }

        Flash("success", $"Recipe '{model.Name.Trim()}' updated successfully.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------------------------------------------------------
    // DELETE: confirmation page -> POST; service blocks when in use
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var recipe = await _recipes.GetByIdAsync(id.Value);
        if (recipe == null) return NotFound();

        ViewBag.OrderItemCount = await _recipes.CountOrderUsageAsync(id.Value);
        ViewBag.LineCount = (await _recipes.GetLinesAsync(id.Value)).Count;
        return View(recipe);
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var (ok, error) = await _recipes.DeleteAsync(id);
        Flash(ok ? "success" : "error",
             ok ? "Recipe deleted successfully."
                : error ?? "Could not delete recipe.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // ACTIVATE / DEACTIVATE
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(int id, bool isActive)
    {
        var (ok, error) = await _recipes.SetActiveAsync(id, isActive);
        Flash(ok ? "success" : "error",
             ok ? (isActive ? "Recipe activated." : "Recipe deactivated.")
                : error ?? "Could not update recipe.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    private async Task LoadIngredientPicks(int? recipeId)
    {
        ViewBag.IngredientPicks = await _recipes.GetIngredientPicksAsync();
        ViewBag.CanManage = CanManage;
        ViewBag.IsEdit = recipeId.HasValue;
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
