using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore.Storage;

namespace KitchenManagementSystem.Services;

/// <summary>One row of the stock overview (ingredient + live stock figures).</summary>
public class StockOverviewItem
{
    public int IngredientId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public string Unit { get; set; } = string.Empty;
    public decimal CostPerUnit { get; set; }
    public decimal ReorderLevel { get; set; }
    public decimal Stock { get; set; }
    public decimal StockValue => Stock * CostPerUnit;
    public string StockStatus { get; set; } = string.Empty; // InStock | Low | Out
}

/// <summary>Summary cards for the inventory overview page.</summary>
public class StockSummary
{
    public int TrackedCount { get; set; }
    public int LowStockCount { get; set; }
    public int OutOfStockCount { get; set; }
    public decimal TotalStockValue { get; set; }
}

/// <summary>A row in the transaction history list.</summary>
public class StockTransactionItem
{
    public int Id { get; set; }
    public int IngredientId { get; set; }
    public string IngredientName { get; set; } = string.Empty;
    public TransactionType TransactionType { get; set; }
    public decimal Quantity { get; set; }
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Admin consistency check row: stored stock vs transaction ledger.</summary>
public class StockConsistencyItem
{
    public int IngredientId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal StoredStock { get; set; }
    public decimal LedgerStock { get; set; }
    public decimal Difference => StoredStock - LedgerStock;
    public bool Matches => Difference == 0m;
}

/// <summary>Result of a stock mutation.</summary>
public record StockOpResult(bool Ok, string? Error = null, decimal NewStock = 0m);

public interface IInventoryService
{
    // ---- Reads ----
    Task<StockSummary> GetSummaryAsync();
    Task<(List<StockOverviewItem> Items, int TotalCount)> SearchStockAsync(
        string? search, int? categoryId, string? stockStatus,
        string sort, int page, int pageSize);
    Task<List<StockOverviewItem>> GetLowStockAsync();
    Task<List<SelectListCategory>> GetCategoriesAsync();
    Task<List<IngredientOption>> GetActiveIngredientsAsync();
    Task<(List<StockTransactionItem> Items, int TotalCount)> SearchTransactionsAsync(
        int? ingredientId, string? type, DateTime? dateFrom, DateTime? dateTo,
        string sort, int page, int pageSize);
    Task<List<StockTransactionItem>> GetIngredientHistoryAsync(int ingredientId, int take = 20);
    Task<List<StockConsistencyItem>> GetConsistencyReportAsync();
    Task<decimal> GetStockAsync(int ingredientId);

    // ---- Writes (all go through the single transactional core) ----
    Task<StockOpResult> StockInAsync(int ingredientId, decimal quantity,
        decimal? unitCost, string? reference, string? notes);

    /// <summary>
    /// Stock In participating in a CALLER-OWNED transaction (e.g. purchase
    /// receiving). Does NOT commit or roll back - the caller controls the
    /// transaction lifetime. On failure returns Ok=false and the caller
    /// should roll back its own transaction.
    /// </summary>
    Task<StockOpResult> StockInInTransactionAsync(int ingredientId, decimal quantity,
        string? reference, string? notes, IDbContextTransaction ambientTx);

    /// <summary>
    /// Generic stock movement inside a CALLER-OWNED transaction (e.g. order
    /// deduction/restore). Sign follows the same rule as the consistency
    /// check: Purchase/Adjustment = +qty, Sale/Wastage = -qty. Does NOT
    /// commit or roll back - the caller controls the transaction.
    /// </summary>
    Task<StockOpResult> StockMovementInTransactionAsync(int ingredientId, TransactionType type,
        decimal quantity, string? reference, string? notes, IDbContextTransaction ambientTx);
    Task<StockOpResult> StockOutAsync(int ingredientId, decimal quantity,
        string? reason, string? reference);
    Task<StockOpResult> AdjustAsync(int ingredientId, decimal countedQuantity, string reason);
}

public class SelectListCategory
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class IngredientOption
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal Stock { get; set; }
}
