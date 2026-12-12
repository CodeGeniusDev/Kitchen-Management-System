namespace KitchenManagementSystem.Models;

public class DashboardViewModel
{
    public string DateRange { get; set; } = "month";
    public DateTime RangeStart { get; set; }
    public DateTime RangeEnd { get; set; }
    public string RangeLabel { get; set; } = string.Empty;

    public decimal? TotalRevenue { get; set; }
    public int TotalOrders { get; set; }
    public int InPipelineCount { get; set; }
    public decimal? InPipelineValue { get; set; }
    public int TotalIngredients { get; set; }
    public int LowStockTotal { get; set; }

    public List<string> ChartLabels { get; set; } = new();
    public List<decimal> ChartValues { get; set; } = new();
    public string ChartGranularity { get; set; } = "day";

    public List<RecentOrderRow> RecentOrders { get; set; } = new();
    public List<LowStockRow> LowStockPreview { get; set; } = new();
    public bool IsManager { get; set; }
}

public class RecentOrderRow
{
    public int Id { get; set; }
    public string CustomerName { get; set; } = "Walk-in";
    public DateTime OrderDate { get; set; }
    public int ItemCount { get; set; }
    public decimal? TotalAmount { get; set; }
    public string Status { get; set; } = "Pending";
}

public class LowStockRow
{
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal InStock { get; set; }
    public decimal ReorderLevel { get; set; }
}
