namespace KitchenManagementSystem.Models;

/// <summary>
/// ViewModel for the Dashboard page - every value is real DB data
/// scoped to the selected date range. Sections the user's role cannot
/// see are simply absent (null/empty), and the service never queries them.
/// </summary>
public class DashboardViewModel
{
    // ---- Range ----
    public string DateRange { get; set; } = "month";   // day|week|month|year|custom
    public DateTime RangeStart { get; set; }
    public DateTime RangeEnd { get; set; }            // inclusive
    public DateTime? PrevStart { get; set; }
    public DateTime? PrevEnd { get; set; }
    public string RangeLabel { get; set; } = string.Empty;

    // ---- Stat cards (null = hidden for this role) ----
    public decimal? TotalRevenue { get; set; }        // Completed orders only
    public decimal? PrevRevenue { get; set; }
    public int? RevenueDeltaPct { get; set; }
    public int TotalOrders { get; set; }
    public int? InPipelineCount { get; set; }         // Pending+Preparing count
    public decimal? InPipelineValue { get; set; }     // hidden for Staff
    public int TotalIngredients { get; set; }
    public int LowStockTotal { get; set; }
    public int OutOfStockTotal { get; set; }
    public decimal? TotalStockValue { get; set; }     // hidden for Staff

    // ---- Orders by status (range) ----
    public int PendingOrders { get; set; }
    public int PreparingOrders { get; set; }
    public int CompletedOrders { get; set; }
    public int CancelledOrders { get; set; }
    public decimal? AvgOrderValue { get; set; }       // Completed only

    // ---- Top recipes (hidden for Staff) ----
    public List<TopRecipeRow> TopRecipesByQty { get; set; } = new();
    public List<TopRecipeRow> TopRecipesByRevenue { get; set; } = new();

    // ---- Chart: revenue per bucket (Completed only; null = hidden for Staff) ----
    public List<string> ChartLabels { get; set; } = new();
    public List<decimal?> ChartValues { get; set; } = new();
    public string ChartGranularity { get; set; } = "day"; // hour|day|month

    // ---- Inventory panels ----
    public List<LowStockRow> LowStockPreview { get; set; } = new();
    public List<StockMovementRow> RecentMovements { get; set; } = new();

    // ---- Purchases & suppliers (hidden for Staff) ----
    public int? PurchasesAwaitingCount { get; set; }
    public decimal? PurchasesAwaitingValue { get; set; }
    public int? PurchasesReceivedCount { get; set; }
    public decimal? PurchasesReceivedSpent { get; set; }   // line-based total
    public int? ActiveSuppliers { get; set; }
    public List<SupplierSpendRow> TopSuppliers { get; set; } = new();

    // ---- Customers (hidden for Staff) ----
    public int? TotalCustomers { get; set; }
    public int? CustomersWithOrders { get; set; }
    public List<CustomerSpendRow> TopCustomers { get; set; } = new();

    // ---- Recent orders ----
    public List<RecentOrderRow> RecentOrders { get; set; } = new();

    // ---- Calendar ----
    public List<string> OrderDates { get; set; } = new();

    public bool IsManager { get; set; }
}

public class TopRecipeRow
{
    public int RecipeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int QuantitySold { get; set; }
    public decimal Revenue { get; set; }
}

public class StockMovementRow
{
    public string IngredientName { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public string? Reference { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class SupplierSpendRow
{
    public int SupplierId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int PurchaseCount { get; set; }
    public decimal Spent { get; set; }   // line-based total of Received purchases
}

public class CustomerSpendRow
{
    public int CustomerId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int OrderCount { get; set; }
    public decimal Spent { get; set; }   // Completed orders only
}

public class RecentOrderRow
{
    public int Id { get; set; }
    public string CustomerName { get; set; } = "Walk-in";
    public DateTime OrderDate { get; set; }
    public int ItemCount { get; set; }
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = "Pending";
}

public class LowStockRow
{
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal InStock { get; set; }
    public decimal ReorderLevel { get; set; }
}
