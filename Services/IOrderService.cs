using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>Order list row.</summary>
public class OrderListItem
{
    public int Id { get; init; }
    public string CustomerName { get; init; } = "Walk-in";
    public int? CustomerId { get; init; }
    public DateTime OrderDate { get; init; }
    public int ItemCount { get; init; }
    public decimal TotalAmount { get; init; }
    public OrderStatus Status { get; init; }
    public string? Notes { get; init; }
}

/// <summary>One stock requirement line for an order (deduction/restore math).</summary>
public class StockRequirement
{
    public int IngredientId { get; init; }
    public required string IngredientName { get; init; }
    public required string Unit { get; init; }
    public decimal Required { get; init; }
    public decimal Available { get; init; }
    public decimal Shortfall => Math.Max(0m, Required - Available);
    public bool IsShort => Shortfall > 0m;
}

/// <summary>Details page model.</summary>
public class OrderDetails
{
    public required Order Order { get; init; }
    public required string CustomerName { get; init; }
    public int? CustomerId { get; init; }
    public List<OrderLineItem> Items { get; init; } = new();
    public List<StockRequirement> Requirements { get; init; } = new();
    public List<StockTransactionItem> StockTransactions { get; init; } = new();
    public bool StockDeducted { get; init; }
    public bool StockRestored { get; init; }
}

public class OrderLineItem
{
    public int RecipeId { get; init; }
    public required string RecipeName { get; init; }
    public int Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal LineTotal => UnitPrice * Quantity;
}

/// <summary>Real-data summary cards for the orders index.</summary>
public class OrderSummary
{
    public int TotalOrders { get; init; }
    public int PendingCount { get; init; }
    public int PreparingCount { get; init; }
    public int CompletedCount { get; init; }
    /// <summary>Revenue = Completed orders only (OrderMetrics rule).</summary>
    public decimal Revenue { get; init; }
    /// <summary>Pending+Preparing order value (in pipeline, not revenue).</summary>
    public decimal InPipelineValue { get; init; }
}

/// <summary>Recipe option for the order form dropdown (active only).</summary>
public class OrderRecipeOption
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public decimal SellingPrice { get; init; }
}

/// <summary>One ingredient line inside a recipe (for form availability math).</summary>
public class RecipeIngredientRef
{
    public int IngredientId { get; init; }
    public required string Name { get; init; }
    public required string Unit { get; init; }
    public decimal Quantity { get; init; }
}

/// <summary>Active recipe + its ingredient requirements + current stock,
/// for the order form's live availability preview.</summary>
public class OrderFormStockData
{
    public List<OrderRecipeOption> Recipes { get; init; } = new();
    public Dictionary<int, List<RecipeIngredientRef>> RecipeIngredients { get; init; } = new();
    public Dictionary<int, decimal> Stock { get; init; } = new();
}

/// <summary>Result of a status transition attempt.</summary>
public record OrderTransitionResult(bool Ok, string? Error = null);

/// <summary>Order module operations.</summary>
public interface IOrderService
{
    Task<OrderSummary> GetSummaryAsync();
    Task<(List<OrderListItem> Items, int TotalCount)> SearchAsync(
        string? search, string? status, int? customerId,
        DateTime? dateFrom, DateTime? dateTo, string sort, int page, int pageSize);
    Task<OrderDetails?> GetDetailsAsync(int id);
    Task<Order?> GetByIdAsync(int id);
    Task<List<OrderLineItem>> GetItemsAsync(int orderId);
    /// <summary>Ingredient requirements aggregated across the whole order.</summary>
    Task<List<StockRequirement>> GetRequirementsAsync(int orderId);
    /// <summary>Same aggregation but from raw (recipeId, qty) lines - for the form preview.</summary>
    Task<List<StockRequirement>> GetRequirementsForLinesAsync(List<(int RecipeId, int Quantity)> lines);
    Task<List<OrderRecipeOption>> GetActiveRecipesAsync();
    /// <summary>Recipes + ingredient requirements + current stock for the form's live preview.</summary>
    Task<OrderFormStockData> GetFormStockDataAsync();
    Task<List<CustomerOption>> GetCustomerOptionsAsync();

    Task<(bool Ok, string? Error, int? OrderId)> CreateAsync(OrderFormModel model);
    /// <summary>Edit allowed only while Pending.</summary>
    Task<(bool Ok, string? Error)> UpdateAsync(int id, OrderFormModel model);
    /// <summary>
    /// One locked transaction: re-read status, validate transition, deduct or
    /// restore stock exactly once. allowedForward = Pending->Preparing->Completed;
    /// cancel = ->Cancelled (restore if deducted). canCancel flag separates
    /// permission from transition validity.
    /// </summary>
    Task<OrderTransitionResult> TransitionAsync(int id, OrderStatus target, bool canCancel);
    /// <summary>Delete only orders that never produced stock ledger rows.</summary>
    Task<(bool Ok, string? Error)> DeleteAsync(int id);
    Task<int> CountStockRowsAsync(int orderId);
}
