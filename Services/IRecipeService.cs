using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>One ingredient line on a recipe (for forms/details).</summary>
public class RecipeLineItem
{
    public int IngredientId { get; set; }
    public string IngredientName { get; set; } = string.Empty;
    public string? Unit { get; set; }
    public bool IngredientActive { get; set; } = true;
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineCost => Quantity * UnitCost;
}

/// <summary>Recipe list row with computed cost/usage.</summary>
public class RecipeListItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal ServingSize { get; set; }
    public decimal SellingPrice { get; set; }
    public bool IsActive { get; set; }
    public int LineCount { get; set; }
    public decimal TotalCost { get; set; }
    public decimal CostPerServing => ServingSize > 0 ? TotalCost / ServingSize : TotalCost;
    public decimal Margin => SellingPrice - TotalCost;
    public bool HasInactiveIngredient { get; set; }
}

/// <summary>Full recipe detail: header + lines + stock feasibility.</summary>
public class RecipeDetails
{
    public Recipe Recipe { get; set; } = null!;
    public List<RecipeLineItem> Lines { get; set; } = new();
    public decimal TotalCost { get; set; }
    public decimal CostPerServing => Recipe.ServingSize > 0 ? TotalCost / Recipe.ServingSize : TotalCost;
    public decimal Margin => Recipe.SellingPrice - TotalCost;
    /// <summary>Whole portions makeable from current stock (0 if any line exceeds stock).</summary>
    public int PortionsMakeable { get; set; }
    public string? LimitingIngredient { get; set; }
}

/// <summary>Minimal recipe reference (for dropdowns / links).</summary>
public class RecipeRef
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

/// <summary>Dropdown option for ingredient pickers (includes live cost+stock for JS preview).</summary>
public class IngredientPick
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal CostPerUnit { get; set; }
    public decimal Stock { get; set; }
    public bool IsActive { get; set; }
}

public interface IRecipeService
{
    Task<(List<RecipeListItem> Items, int TotalCount)> SearchAsync(
        string? search, string? status, string sort, int page, int pageSize);
    Task<RecipeDetails?> GetDetailsAsync(int id);
    Task<Recipe?> GetByIdAsync(int id);
    Task<List<RecipeLineItem>> GetLinesAsync(int recipeId);
    /// <summary>Server-side recipe cost - Orders can reuse this later.</summary>
    Task<decimal> GetRecipeCostAsync(int recipeId);
    Task<List<RecipeRef>> GetActiveRecipesAsync();
    Task<List<IngredientPick>> GetIngredientPicksAsync();
    Task<int> CountOrderUsageAsync(int recipeId);

    /// <summary>Create recipe + lines in ONE transaction.</summary>
    Task<(bool Ok, string? Error, int? RecipeId)> CreateAsync(RecipeFormModel model);
    /// <summary>Update header + replace lines in ONE transaction.</summary>
    Task<(bool Ok, string? Error)> UpdateAsync(int id, RecipeFormModel model);
    /// <summary>Delete lines + recipe in ONE transaction. Caller must check usage first.</summary>
    Task<(bool Ok, string? Error)> DeleteAsync(int id);
    Task<(bool Ok, string? Error)> SetActiveAsync(int id, bool isActive);
}
