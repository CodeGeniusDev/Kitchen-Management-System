using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Category CRUD. Business rules: unique name (case-insensitive),
/// delete blocked while any ingredient references the category.
/// </summary>
public class CategoryService : ICategoryService
{
    private readonly KitchenDbContext _db;

    public CategoryService(KitchenDbContext db) => _db = db;

    public async Task<(List<CategoryListItem> Items, int TotalCount)> SearchAsync(
        string? search, string sort, int page, int pageSize)
    {
        var query = _db.Categories.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(c => c.Name.Contains(search) ||
                                     (c.Description != null && c.Description.Contains(search)));

        // Ingredient counts per category (real data)
        var counts = await _db.Ingredients
            .GroupBy(i => i.CategoryId)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Count);

        var total = await query.CountAsync();

        // Sort in memory: ingredient-count ordering cannot be translated to SQL
        // without a join subquery, and the category table is small.
        var all = await query.OrderBy(c => c.Name).ToListAsync();
        var sorted = sort switch
        {
            "name_desc" => all.OrderByDescending(c => c.Name).ToList(),
            "ingredients" => all.OrderBy(c => counts.GetValueOrDefault(c.Id)).ToList(),
            "ingredients_desc" => all.OrderByDescending(c => counts.GetValueOrDefault(c.Id)).ToList(),
            _ => all
        };

        var items = sorted
            .Skip((Math.Max(page, 1) - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new CategoryListItem
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                IngredientCount = counts.GetValueOrDefault(c.Id)
            })
            .ToList();

        return (items, total);
    }

    public Task<Category?> GetByIdAsync(int id) => _db.Categories.FindAsync(id).AsTask();

    public Task<Category?> GetWithIngredientsAsync(int id) =>
        _db.Categories
            .Include(c => c.Ingredients.OrderBy(i => i.Name))
            .FirstOrDefaultAsync(c => c.Id == id);

    public Task<int> CountIngredientsAsync(int categoryId) =>
        _db.Ingredients.CountAsync(i => i.CategoryId == categoryId);

    public async Task<(bool Ok, string? Error)> CreateAsync(CategoryFormModel model)
    {
        var name = model.Name.Trim();
        if (await _db.Categories.AnyAsync(c => c.Name.ToLower() == name.ToLower()))
            return (false, $"A category named '{name}' already exists.");

        _db.Categories.Add(new Category
        {
            Name = name,
            Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim()
        });
        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> UpdateAsync(int id, CategoryFormModel model)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category == null) return (false, "Category not found.");

        var name = model.Name.Trim();
        // Unique rule kept even when the name is unchanged (exclude self)
        if (await _db.Categories.AnyAsync(c => c.Id != id && c.Name.ToLower() == name.ToLower()))
            return (false, $"A category named '{name}' already exists.");

        category.Name = name;
        category.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> DeleteAsync(int id)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category == null) return (false, "Category not found.");

        var usage = await CountIngredientsAsync(id);
        if (usage > 0)
            return (false, $"This category is used by {usage} ingredient(s) and cannot be deleted.");

        _db.Categories.Remove(category);
        await _db.SaveChangesAsync();
        return (true, null);
    }
}
