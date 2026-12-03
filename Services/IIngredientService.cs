using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>Ingredient list row: entity + computed stock info.</summary>
public class IngredientListItem
{
    public required Ingredient Ingredient { get; init; }
    public string? CategoryName { get; init; }
    public decimal Stock { get; init; }
    public string StockStatus { get; init; } = "InStock"; // InStock | Low | Out
}

/// <summary>Usage counts across tables that reference an ingredient.</summary>
public class IngredientUsage
{
    public int Inventories { get; set; }
    public int StockTransactions { get; set; }
    public int RecipeItems { get; set; }
    public int PurchaseItems { get; set; }
    public int Total => Inventories + StockTransactions + RecipeItems + PurchaseItems;
}

/// <summary>Detail page model: ingredient + stock + usage + recipe names.</summary>
public class IngredientDetails
{
    public required Ingredient Ingredient { get; init; }
    public decimal Stock { get; init; }
    public string StockStatus { get; init; } = "InStock";
    public List<RecipeRef> UsedInRecipes { get; init; } = new();
}

/// <summary>Ingredient module operations.</summary>
public interface IIngredientService
{
    Task<(List<IngredientListItem> Items, int TotalCount)> SearchAsync(
        string? search, int? categoryId, string? stockStatus, string sort,
        int page, int pageSize);
    Task<IngredientDetails?> GetDetailsAsync(int id);
    Task<Ingredient?> GetByIdAsync(int id);
    Task<List<CategoryOption>> GetCategoryOptionsAsync();
    Task<(bool Ok, string? Error)> CreateAsync(IngredientFormViewModel model);
    Task<(bool Ok, string? Error)> UpdateAsync(IngredientFormViewModel model);
    Task<IngredientUsage> GetUsageAsync(int id);
    /// <summary>Deletes only when unreferenced; returns usage info on failure.</summary>
    Task<(bool Ok, string? Error, IngredientUsage? Usage)> DeleteAsync(int id);
}

public record CategoryOption(int Id, string Name);
