using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// CRUD operations for the Ingredients module.
/// All data comes from the real MySQL database via EF Core - no mock data.
/// </summary>
public class IngredientsController : Controller
{
    private const int PageSize = 10;

    private readonly KitchenDbContext _db;

    public IngredientsController(KitchenDbContext db)
    {
        _db = db;
    }

    // ---------------------------------------------------------
    // LIST: search by name, filter by category, paginated
    // ---------------------------------------------------------
    public async Task<IActionResult> Index(string? search, int? categoryId, int page = 1)
    {
        var query = _db.Ingredients
            .Include(i => i.Category)
            .AsQueryable();

        // Search by ingredient name
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(i => i.Name.Contains(search));
        }

        // Filter by category
        if (categoryId.HasValue && categoryId.Value > 0)
        {
            query = query.Where(i => i.CategoryId == categoryId.Value);
        }

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)PageSize);
        page = Math.Clamp(page, 1, Math.Max(totalPages, 1));

        var ingredients = await query
            .OrderBy(i => i.Name)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        // Keep filter values for the view
        ViewBag.Search = search;
        ViewBag.CategoryId = categoryId;
        ViewBag.Page = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = totalCount;

        await LoadCategoryDropdown(categoryId);
        return View(ingredients);
    }

    // ---------------------------------------------------------
    // DETAILS
    // ---------------------------------------------------------
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var ingredient = await _db.Ingredients
            .Include(i => i.Category)
            .FirstOrDefaultAsync(i => i.Id == id);

        return ingredient == null ? NotFound() : View(ingredient);
    }

    // ---------------------------------------------------------
    // CREATE
    // ---------------------------------------------------------
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadCategoryDropdown();
        return View(new IngredientFormViewModel { IsActive = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(IngredientFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadCategoryDropdown(model.CategoryId);
            return View(model);
        }

        var ingredient = new Ingredient
        {
            Name = model.Name.Trim(),
            CategoryId = model.CategoryId,
            Unit = model.Unit.Trim(),
            CostPerUnit = model.CostPerUnit,
            ReorderLevel = model.ReorderLevel,
            IsActive = model.IsActive
        };

        _db.Ingredients.Add(ingredient);
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Ingredient '{ingredient.Name}' created successfully.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // EDIT
    // ---------------------------------------------------------
    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var ingredient = await _db.Ingredients.FindAsync(id);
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

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(IngredientFormViewModel model)
    {
        var id = model.Id;

        if (!ModelState.IsValid)
        {
            await LoadCategoryDropdown(model.CategoryId);
            return View(model);
        }

        var ingredient = await _db.Ingredients.FindAsync(id);
        if (ingredient == null) return NotFound();

        ingredient.Name = model.Name.Trim();
        ingredient.CategoryId = model.CategoryId;
        ingredient.Unit = model.Unit.Trim();
        ingredient.CostPerUnit = model.CostPerUnit;
        ingredient.ReorderLevel = model.ReorderLevel;
        ingredient.IsActive = model.IsActive;

        try
        {
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Ingredient '{ingredient.Name}' updated successfully.";
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "Could not update the ingredient. Please try again.";
        }

        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // DELETE (confirmation page -> POST actually deletes)
    // ---------------------------------------------------------
    [HttpGet]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();

        var ingredient = await _db.Ingredients
            .Include(i => i.Category)
            .FirstOrDefaultAsync(i => i.Id == id);

        return ingredient == null ? NotFound() : View(ingredient);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var ingredient = await _db.Ingredients.FindAsync(id);
        if (ingredient == null) return NotFound();

        try
        {
            // Remove operational rows that reference this ingredient first,
            // otherwise the database foreign keys would reject the delete.
            var inventories = await _db.Inventories
                .Where(i => i.IngredientId == id).ToListAsync();
            var transactions = await _db.StockTransactions
                .Where(t => t.IngredientId == id).ToListAsync();
            var recipeItems = await _db.RecipeIngredients
                .Where(r => r.IngredientId == id).ToListAsync();
            var purchaseItems = await _db.PurchaseItems
                .Where(p => p.IngredientId == id).ToListAsync();

            _db.Inventories.RemoveRange(inventories);
            _db.StockTransactions.RemoveRange(transactions);
            _db.RecipeIngredients.RemoveRange(recipeItems);
            _db.PurchaseItems.RemoveRange(purchaseItems);
            _db.Ingredients.Remove(ingredient);

            await _db.SaveChangesAsync();

            TempData["Success"] = $"Ingredient '{ingredient.Name}' deleted successfully.";
        }
        catch (DbUpdateException)
        {
            // FK or other database error - show a friendly message.
            TempData["Error"] = $"Could not delete '{ingredient.Name}' because it is still referenced by other records.";
        }

        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // Helper: populate the Category dropdown
    // ---------------------------------------------------------
    private async Task LoadCategoryDropdown(int? selectedId = null)
    {
        var categories = await _db.Categories
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.Name,
                Selected = c.Id == selectedId
            })
            .ToListAsync();

        ViewBag.Categories = categories;
    }
}
