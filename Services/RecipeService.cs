using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Recipe CRUD + server-side cost calculation.
/// Units: RecipeIngredients has NO unit column - a line quantity is always
/// expressed in the ingredient's own Unit (Ingredients.Unit). No conversion
/// is needed or possible; the UI displays the ingredient's unit.
/// All multi-row writes (header + lines) run in ONE DB transaction.
/// </summary>
public class RecipeService : IRecipeService
{
    private readonly KitchenDbContext _db;

    public RecipeService(KitchenDbContext db) => _db = db;

    /// <summary>Per-recipe cost+linecount aggregate (EF-translatable).</summary>
    private IQueryable<RecipeCostAgg> CostAggs() =>
        _db.RecipeIngredients
            .Join(_db.Ingredients,
                ri => ri.IngredientId, i => i.Id,
                (ri, i) => new { ri.RecipeId, ri.Quantity, i.CostPerUnit, i.IsActive })
            .GroupBy(x => x.RecipeId)
            .Select(g => new RecipeCostAgg
            {
                RecipeId = g.Key,
                TotalCost = g.Sum(x => x.Quantity * x.CostPerUnit),
                LineCount = g.Count(),
                HasInactive = g.Any(x => !x.IsActive)
            });

    private sealed class RecipeCostAgg
    {
        public int RecipeId { get; init; }
        public decimal TotalCost { get; init; }
        public int LineCount { get; init; }
        public bool HasInactive { get; init; }
    }

    public async Task<(List<RecipeListItem> Items, int TotalCount)> SearchAsync(
        string? search, string? status, string sort, int page, int pageSize)
    {
        var aggs = CostAggs();
        var query =
            from r in _db.Recipes
            join a in aggs on r.Id equals a.RecipeId into aj
            from a in aj.DefaultIfEmpty()
            select new { Recipe = r, Agg = a };

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(x => x.Recipe.Name.Contains(search));

        query = status switch
        {
            "active" => query.Where(x => x.Recipe.IsActive),
            "inactive" => query.Where(x => !x.Recipe.IsActive),
            _ => query
        };

        // NOTE: order directly on the joined aggregate column - a conditional
        // (? : null-check) is NOT translatable by Pomelo for ordering.
        query = sort switch
        {
            "name_desc" => query.OrderByDescending(x => x.Recipe.Name),
            "price" => query.OrderBy(x => x.Recipe.SellingPrice),
            "price_desc" => query.OrderByDescending(x => x.Recipe.SellingPrice),
            "cost" => query.OrderBy(x => x.Agg.TotalCost),
            "cost_desc" => query.OrderByDescending(x => x.Agg.TotalCost),
            _ => query.OrderBy(x => x.Recipe.Name)
        };

        var total = await query.CountAsync();
        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        var items = rows.Select(x => new RecipeListItem
        {
            Id = x.Recipe.Id,
            Name = x.Recipe.Name,
            ServingSize = x.Recipe.ServingSize,
            SellingPrice = x.Recipe.SellingPrice,
            IsActive = x.Recipe.IsActive,
            LineCount = x.Agg?.LineCount ?? 0,
            TotalCost = x.Agg?.TotalCost ?? 0m,
            HasInactiveIngredient = x.Agg?.HasInactive ?? false
        }).ToList();

        return (items, total);
    }

    public async Task<RecipeDetails?> GetDetailsAsync(int id)
    {
        var recipe = await _db.Recipes.FirstOrDefaultAsync(r => r.Id == id);
        if (recipe == null) return null;

        var details = new RecipeDetails { Recipe = recipe };
        details.Lines = await GetLinesAsync(id);
        details.TotalCost = details.Lines.Sum(l => l.LineCost);

        // Portions makeable = min over lines of floor(stock / qty); limiting = argmin.
        var lineIds = details.Lines.Select(l => l.IngredientId).ToList();
        var stocks = await _db.Inventories
            .Where(v => lineIds.Contains(v.IngredientId))
            .GroupBy(v => v.IngredientId)
            .Select(g => new { IngredientId = g.Key, Qty = g.Sum(x => x.QuantityInStock) })
            .ToDictionaryAsync(s => s.IngredientId, s => s.Qty);

        var portions = int.MaxValue;
        string? limiting = null;
        foreach (var line in details.Lines)
        {
            var stock = stocks.GetValueOrDefault(line.IngredientId);
            var can = line.Quantity > 0 ? (int)Math.Floor(stock / line.Quantity) : 0;
            if (can < portions) { portions = can; limiting = line.IngredientName; }
        }
        details.PortionsMakeable = portions == int.MaxValue ? 0 : portions;
        details.LimitingIngredient = limiting;
        return details;
    }

    public async Task<Recipe?> GetByIdAsync(int id) =>
        await _db.Recipes.FirstOrDefaultAsync(r => r.Id == id);

    public async Task<List<RecipeLineItem>> GetLinesAsync(int recipeId)
    {
        return await (
            from ri in _db.RecipeIngredients
            join i in _db.Ingredients on ri.IngredientId equals i.Id
            where ri.RecipeId == recipeId
            orderby i.Name
            select new RecipeLineItem
            {
                IngredientId = i.Id,
                IngredientName = i.Name,
                Unit = i.Unit,
                IngredientActive = i.IsActive,
                Quantity = ri.Quantity,
                UnitCost = i.CostPerUnit
            }).ToListAsync();
    }

    public async Task<decimal> GetRecipeCostAsync(int recipeId)
    {
        return await _db.RecipeIngredients
            .Where(ri => ri.RecipeId == recipeId)
            .Join(_db.Ingredients, ri => ri.IngredientId, i => i.Id,
                (ri, i) => ri.Quantity * i.CostPerUnit)
            .SumAsync(c => (decimal?)c) ?? 0m;
    }

    public async Task<List<RecipeRef>> GetActiveRecipesAsync() =>
        await _db.Recipes.Where(r => r.IsActive).OrderBy(r => r.Name)
            .Select(r => new RecipeRef { Id = r.Id, Name = r.Name })
            .ToListAsync();

    public async Task<List<IngredientPick>> GetIngredientPicksAsync()
    {
        var stockSums = _db.Inventories
            .GroupBy(v => v.IngredientId)
            .Select(g => new { IngredientId = g.Key, Qty = g.Sum(x => x.QuantityInStock) });

        var query =
            from i in _db.Ingredients
            join s in stockSums on i.Id equals s.IngredientId into sj
            from s in sj.DefaultIfEmpty()
            where i.IsActive
            orderby i.Name
            select new IngredientPick
            {
                Id = i.Id,
                Name = i.Name,
                Unit = i.Unit,
                CostPerUnit = i.CostPerUnit,
                Stock = s != null ? s.Qty : 0m,
                IsActive = i.IsActive
            };
        return await query.ToListAsync();
    }

    public Task<int> CountOrderUsageAsync(int recipeId) =>
        _db.OrderItems.CountAsync(oi => oi.RecipeId == recipeId);

    // ---------------------------------------------------------
    // WRITES - header + lines in ONE transaction
    // ---------------------------------------------------------

    public async Task<(bool Ok, string? Error, int? RecipeId)> CreateAsync(RecipeFormModel model)
    {
        var validation = await ValidateLinesAsync(model.Lines, existingIngredientIds: null);
        if (validation != null) return (false, validation, null);

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var recipe = new Recipe
            {
                Name = model.Name.Trim(),
                Description = model.Description,
                PreparationTimeMinutes = model.PreparationTimeMinutes,
                ServingSize = model.ServingSize,
                SellingPrice = model.SellingPrice,
                IsActive = model.IsActive
            };
            _db.Recipes.Add(recipe);
            await _db.SaveChangesAsync(); // populates recipe.Id

            foreach (var line in DedupLines(model.Lines))
            {
                _db.RecipeIngredients.Add(new RecipeIngredient
                {
                    RecipeId = recipe.Id,
                    IngredientId = line.IngredientId,
                    Quantity = line.Quantity
                });
            }
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return (true, null, recipe.Id);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync();
            return (false, "Could not save the recipe. Please try again.", null);
        }
    }

    public async Task<(bool Ok, string? Error)> UpdateAsync(int id, RecipeFormModel model)
    {
        var recipe = await _db.Recipes.FirstOrDefaultAsync(r => r.Id == id);
        if (recipe == null) return (false, "Recipe not found.");

        // Inactive ingredients already on the recipe may stay; NEW inactive lines are rejected.
        var existingIds = await _db.RecipeIngredients
            .Where(ri => ri.RecipeId == id)
            .Select(ri => ri.IngredientId)
            .ToListAsync();
        var validation = await ValidateLinesAsync(model.Lines, existingIds);
        if (validation != null) return (false, validation);

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            recipe.Name = model.Name.Trim();
            recipe.Description = model.Description;
            recipe.PreparationTimeMinutes = model.PreparationTimeMinutes;
            recipe.ServingSize = model.ServingSize;
            recipe.SellingPrice = model.SellingPrice;
            recipe.IsActive = model.IsActive;

            // Replace all lines atomically.
            var oldLines = await _db.RecipeIngredients.Where(ri => ri.RecipeId == id).ToListAsync();
            _db.RecipeIngredients.RemoveRange(oldLines);
            await _db.SaveChangesAsync();

            foreach (var line in DedupLines(model.Lines))
            {
                _db.RecipeIngredients.Add(new RecipeIngredient
                {
                    RecipeId = id,
                    IngredientId = line.IngredientId,
                    Quantity = line.Quantity
                });
            }
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return (true, null);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync();
            return (false, "Could not update the recipe. Please try again.");
        }
    }

    public async Task<(bool Ok, string? Error)> DeleteAsync(int id)
    {
        var usage = await CountOrderUsageAsync(id);
        if (usage > 0)
            return (false, $"Cannot delete: this recipe is used in {usage} order item(s). Deactivate it instead.");

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var recipe = await _db.Recipes.FirstOrDefaultAsync(r => r.Id == id);
            if (recipe == null) { await tx.RollbackAsync(); return (false, "Recipe not found."); }

            var lines = await _db.RecipeIngredients.Where(ri => ri.RecipeId == id).ToListAsync();
            _db.RecipeIngredients.RemoveRange(lines);
            _db.Recipes.Remove(recipe);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return (true, null);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync();
            return (false, "Could not delete the recipe. Please try again.");
        }
    }

    public async Task<(bool Ok, string? Error)> SetActiveAsync(int id, bool isActive)
    {
        var recipe = await _db.Recipes.FirstOrDefaultAsync(r => r.Id == id);
        if (recipe == null) return (false, "Recipe not found.");
        recipe.IsActive = isActive;
        await _db.SaveChangesAsync();
        return (true, null);
    }

    // ---------------------------------------------------------
    // Validation helpers
    // ---------------------------------------------------------

    /// <summary>Server-side line validation: non-empty, qty>0, no dupes, ingredients exist.</summary>
    private async Task<string?> ValidateLinesAsync(
        List<RecipeLineInput> lines, List<int>? existingIngredientIds)
    {
        var valid = lines.Where(l => l.IngredientId > 0).ToList();
        if (valid.Count == 0)
            return "A recipe needs at least one ingredient.";
        if (valid.Any(l => l.Quantity <= 0))
            return "Every ingredient quantity must be greater than zero.";
        if (valid.Select(l => l.IngredientId).Distinct().Count() != valid.Count)
            return "The same ingredient cannot appear twice in one recipe.";

        var ids = valid.Select(l => l.IngredientId).ToList();
        var ingredients = await _db.Ingredients
            .Where(i => ids.Contains(i.Id))
            .Select(i => new { i.Id, i.IsActive })
            .ToListAsync();

        if (ingredients.Count != ids.Distinct().Count())
            return "One or more selected ingredients no longer exist.";

        // New lines must use active ingredients; pre-existing inactive lines may stay.
        var allowedInactive = existingIngredientIds?.ToHashSet() ?? new HashSet<int>();
        if (ingredients.Any(i => !i.IsActive && !allowedInactive.Contains(i.Id)))
            return "One or more selected ingredients are inactive.";

        return null;
    }

    private static List<RecipeLineInput> DedupLines(List<RecipeLineInput> lines) =>
        lines.Where(l => l.IngredientId > 0 && l.Quantity > 0)
             .GroupBy(l => l.IngredientId)
             .Select(g => g.First())
             .ToList();
}
