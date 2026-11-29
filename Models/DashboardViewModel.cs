namespace KitchenManagementSystem.Models;

/// <summary>
/// ViewModel for the Dashboard page.
/// Stats marked "preview" are real DB counts where possible;
/// chart values are real monthly order totals.
/// </summary>
public class DashboardViewModel
{
    // Stat cards
    public decimal TotalRevenue { get; set; }
    public int TotalOrders { get; set; }
    public int TotalIngredients { get; set; }
    public int LowStockTotal { get; set; }

    // Bar chart: last 6 months of order totals (real data)
    public List<string> ChartLabels { get; set; } = new();
    public List<decimal> ChartValues { get; set; } = new();

    // Recent orders table
    public List<RecentOrderRow> RecentOrders { get; set; } = new();

    // Inventory health panel (real low-stock items, top 5 preview)
    public List<LowStockRow> LowStockPreview { get; set; } = new();

    // Distinct order dates for calendar dots (ISO yyyy-MM-dd)
    public List<string> OrderDates { get; set; } = new();

    public string DateRange { get; set; } = "month";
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
