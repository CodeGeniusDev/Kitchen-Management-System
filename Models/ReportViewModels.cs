using KitchenManagementSystem.Services;

namespace KitchenManagementSystem.Models;

// ---------- Shared filter/view state ----------
public class ReportViewBase
{
    public ReportFilter Filter { get; set; } = new();
    public string RangeLabel { get; set; } = string.Empty;
    public string? RangeError { get; set; }
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public bool IsPrint { get; set; }
    public bool PrintLimitHit { get; set; }
}

// ---------- Inventory (snapshot — no date range) ----------
public class InventoryReportRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Unit { get; set; } = "";
    public decimal Stock { get; set; }
    public decimal ReorderLevel { get; set; }
    public string Status { get; set; } = "";   // In stock | Low | Out
    public decimal? UnitCost { get; set; }     // null for Staff (no money)
    public decimal? StockValue { get; set; }   // null for Staff
}

public class InventoryReport : ReportViewBase
{
    public List<InventoryReportRow> Items { get; set; } = new();
    public int IngredientCount { get; set; }
    public int LowCount { get; set; }
    public int OutCount { get; set; }
    public decimal? TotalStockValue { get; set; } // null for Staff
    public List<CategoryOption> Categories { get; set; } = new();
}

// ---------- Purchases ----------
public class PurchaseReportRow
{
    public int Id { get; set; }
    public DateTime PurchaseDate { get; set; }
    public string Supplier { get; set; } = "";
    public string Status { get; set; } = "";
    public int ItemCount { get; set; }
    public decimal Total { get; set; } // line-based
}

public class PurchaseReport : ReportViewBase
{
    public List<PurchaseReportRow> Items { get; set; } = new();
    public int PurchaseCount { get; set; }
    public decimal ReceivedSpent { get; set; }
    public decimal AwaitingValue { get; set; }
    public int CancelledCount { get; set; }
    public List<SupplierOption> Suppliers { get; set; } = new();
}

// ---------- Orders ----------
public class OrderReportRow
{
    public int Id { get; set; }
    public DateTime OrderDate { get; set; }
    public string Customer { get; set; } = "Walk-in";
    public int ItemCount { get; set; }
    public decimal Total { get; set; }
    public string Status { get; set; } = "";
}

public class RecipeSalesRow
{
    public int RecipeId { get; set; }
    public string Name { get; set; } = "";
    public int QuantitySold { get; set; }
    public decimal Revenue { get; set; }
}

public class OrderReport : ReportViewBase
{
    public List<OrderReportRow> Items { get; set; } = new();
    public decimal Revenue { get; set; }        // Completed only
    public int PipelineCount { get; set; }      // Pending + Preparing
    public decimal PipelineValue { get; set; }
    public int CancelledCount { get; set; }
    public decimal AvgOrderValue { get; set; }  // Completed only
    public List<RecipeSalesRow> TopRecipes { get; set; } = new(); // non-cancelled
    public List<CustomerOption> Customers { get; set; } = new();
}

// ---------- Stock movements ----------
public class StockMovementReportRow
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public string Ingredient { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "";
    public string Source { get; set; } = "";    // display label
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public decimal? Value { get; set; }         // null when not computable / Staff
}

public class StockMovementReport : ReportViewBase
{
    public List<StockMovementReportRow> Items { get; set; } = new();
    public int MovementCount { get; set; }
    public decimal TotalQuantity { get; set; }
    public int WastageCount { get; set; }
    public decimal WastageQuantity { get; set; }
    public List<IngredientQtyRow> ByIngredient { get; set; } = new();
    public decimal? TotalValue { get; set; }    // stock-in only, manager only
    public List<CategoryOption> Categories { get; set; } = new();
    public List<IngredientOption> Ingredients { get; set; } = new();
}

public class IngredientQtyRow
{
    public string Name { get; set; } = "";
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "";
}
