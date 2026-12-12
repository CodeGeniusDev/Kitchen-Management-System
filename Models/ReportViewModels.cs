using KitchenManagementSystem.Services;

namespace KitchenManagementSystem.Models;

// ---------- Shared filter/view state ----------
/// <summary>Shared filters and paging state for report pages.</summary>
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
/// <summary>One ingredient row in the inventory snapshot report.</summary>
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

/// <summary>Inventory report data, with money fields omitted for Staff.</summary>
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
/// <summary>One purchase row with total calculated from its lines.</summary>
public class PurchaseReportRow
{
    public int Id { get; set; }
    public DateTime PurchaseDate { get; set; }
    public string Supplier { get; set; } = "";
    public string Status { get; set; } = "";
    public int ItemCount { get; set; }
    public decimal Total { get; set; } // line-based
}

/// <summary>Filtered purchase rows and summary totals.</summary>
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
/// <summary>One order row in the read-only orders report.</summary>
public class OrderReportRow
{
    public int Id { get; set; }
    public DateTime OrderDate { get; set; }
    public string Customer { get; set; } = "Walk-in";
    public int ItemCount { get; set; }
    public decimal Total { get; set; }
    public string Status { get; set; } = "";
}

/// <summary>Filtered orders and completed-only revenue summaries.</summary>
public class OrderReport : ReportViewBase
{
    public List<OrderReportRow> Items { get; set; } = new();
    public decimal Revenue { get; set; }        // Completed only
    public int PipelineCount { get; set; }      // Pending + Preparing
    public decimal PipelineValue { get; set; }
    public int CancelledCount { get; set; }
    public decimal AvgOrderValue { get; set; }  // Completed only
    public List<CustomerOption> Customers { get; set; } = new();
}

