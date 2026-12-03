using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Ingredient CRUD + stock-aware listing.
/// Stock = SUM(Inventories.QuantityInStock); ingredients with no inventory
/// row count as stock 0 (never NULL).
/// </summary>
public class IngredientService : IIngredientService
{
    private readonly KitchenDbContext _db;

    public IngredientService(KitchenDbContext db) => _db = db;

    /// <summary>Stock per ingredient as a grouped subquery (0-fill handled by caller join).</summary>
    private IQueryable<StockSum> StockSums() =>
        _db.Inventories
            .GroupBy(inv => inv.IngredientId)
            .Select(g => new StockSum { IngredientId = g.Key, Qty = g.Sum(x => x.QuantityInStock) });

    private sealed class StockSum
    {
        public int IngredientId { get; init; }
        public decimal Qty { get; init; }
    }

    private static string StatusOf(decimal stock, decimal reorder) =>
        stock <= 0 ? "Out" : stock <= reorder ? "Low" : "InStock";

    public async Task<(List<IngredientListItem> Items, int TotalCount)> SearchAsync(
        string? search, int? categoryId, string? stockStatus,
        string sort, int page, int pageSize)
    {
        // LEFT JOIN ingredients -> stock sums so missing inventory = NULL -> 0.
        // (EF cannot translate a conditional on the joined entity, so we keep
        // the stock nullable here and coalesce with ?? 0m in filters/selects.)
        var query =
            from i in _db.Ingredients
            join s in StockSums() on i.Id equals s.IngredientId into sj
            from s in sj.DefaultIfEmpty()
            select new
            {
                Ingredient = i,
                CategoryName = i.Category != null ? i.Category.Name : null,
                StockNullable = (decimal?)s.Qty
            };

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(x => x.Ingredient.Name.Contains(search));

        if (categoryId is > 0)
            query = query.Where(x => x.Ingredient.CategoryId == categoryId);

        query = stockStatus switch
        {
            "out" => query.Where(x => (x.StockNullable ?? 0m) <= 0),
            "low" => query.Where(x => (x.StockNullable ?? 0m) > 0 && (x.StockNullable ?? 0m) <= x.Ingredient.ReorderLevel),
            "instock" => query.Where(x => (x.StockNullable ?? 0m) > x.Ingredient.ReorderLevel),
            _ => query
        };

        var total = await query.CountAsync();

        query = sort switch
        {
            "name_desc" => query.OrderByDescending(x => x.Ingredient.Name),
            "cost" => query.OrderBy(x => x.Ingredient.CostPerUnit),
            "cost_desc" => query.OrderByDescending(x => x.Ingredient.CostPerUnit),
            "stock" => query.OrderBy(x => x.StockNullable ?? 0m),
            "stock_desc" => query.OrderByDescending(x => x.StockNullable ?? 0m),
            _ => query.OrderBy(x => x.Ingredient.Name)
        };

        var rows = await query
            .Skip((Math.Max(page, 1) - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new IngredientListItem
            {
                Ingredient = x.Ingredient,
                CategoryName = x.CategoryName,
                Stock = x.StockNullable ?? 0m,
                StockStatus = (x.StockNullable ?? 0m) <= 0 ? "Out"
                    : (x.StockNullable ?? 0m) <= x.Ingredient.ReorderLevel ? "Low" : "InStock"
            })
            .ToListAsync();

        return (rows, total);
    }

    public async Task<IngredientDetails?> GetDetailsAsync(int id)
    {
        var ingredient = await _db.Ingredients
            .Include(i => i.Category)
            .FirstOrDefaultAsync(i => i.Id == id);
        if (ingredient == null) return null;

        var stock = await _db.Inventories.Where(i => i.IngredientId == id)
            .SumAsync(i => (decimal?)i.QuantityInStock) ?? 0m;

        var recipeRefs = await _db.RecipeIngredients
            .Where(r => r.IngredientId == id && r.Recipe != null)
            .Select(r => new RecipeRef { Id = r.Recipe!.Id, Name = r.Recipe.Name })
            .Distinct()
            .OrderBy(n => n.Name)
            .ToListAsync();

        return new IngredientDetails
        {
            Ingredient = ingredient,
            Stock = stock,
            StockStatus = StatusOf(stock, ingredient.ReorderLevel),
            UsedInRecipes = recipeRefs
        };
    }

    public Task<Ingredient?> GetByIdAsync(int id) =>
        _db.Ingredients.Include(i => i.Category).FirstOrDefaultAsync(i => i.Id == id);

    public async Task<List<CategoryOption>> GetCategoryOptionsAsync()
    {
        var cats = await _db.Categories.OrderBy(c => c.Name)
            .Select(c => new { c.Id, c.Name }).ToListAsync();
        return cats.Select(c => new CategoryOption(c.Id, c.Name)).ToList();
    }

    public async Task<(bool Ok, string? Error)> CreateAsync(IngredientFormViewModel model)
    {
        _db.Ingredients.Add(new Ingredient
        {
            Name = model.Name.Trim(),
            CategoryId = model.CategoryId,
            Unit = model.Unit.Trim(),
            CostPerUnit = model.CostPerUnit,
            ReorderLevel = model.ReorderLevel,
            IsActive = model.IsActive
        });
        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> UpdateAsync(IngredientFormViewModel model)
    {
        var ingredient = await _db.Ingredients.FindAsync(model.Id);
        if (ingredient == null) return (false, "Ingredient not found.");

        ingredient.Name = model.Name.Trim();
        ingredient.CategoryId = model.CategoryId;
        ingredient.Unit = model.Unit.Trim();
        ingredient.CostPerUnit = model.CostPerUnit;
        ingredient.ReorderLevel = model.ReorderLevel;
        ingredient.IsActive = model.IsActive;

        try
        {
            await _db.SaveChangesAsync();
            return (true, null);
        }
        catch (DbUpdateException)
        {
            return (false, "Could not update the ingredient. Please try again.");
        }
    }

    public async Task<IngredientUsage> GetUsageAsync(int id) => new()
    {
        Inventories = await _db.Inventories.CountAsync(i => i.IngredientId == id),
        StockTransactions = await _db.StockTransactions.CountAsync(t => t.IngredientId == id),
        RecipeItems = await _db.RecipeIngredients.CountAsync(r => r.IngredientId == id),
        PurchaseItems = await _db.PurchaseItems.CountAsync(p => p.IngredientId == id)
    };

    public async Task<(bool Ok, string? Error, IngredientUsage? Usage)> DeleteAsync(int id)
    {
        var ingredient = await _db.Ingredients.FindAsync(id);
        if (ingredient == null) return (false, "Ingredient not found.", null);

        var usage = await GetUsageAsync(id);
        if (usage.Total > 0)
            return (false,
                $"'{ingredient.Name}' is used by {usage.Total} record(s) " +
                $"({usage.Inventories} inventory, {usage.StockTransactions} stock transactions, " +
                $"{usage.RecipeItems} recipe items, {usage.PurchaseItems} purchase items) and cannot be deleted.",
                usage);

        _db.Ingredients.Remove(ingredient);
        try
        {
            await _db.SaveChangesAsync();
            return (true, null, usage);
        }
        catch (DbUpdateException)
        {
            return (false, $"Could not delete '{ingredient.Name}' because it is still referenced by other records.", usage);
        }
    }
}
