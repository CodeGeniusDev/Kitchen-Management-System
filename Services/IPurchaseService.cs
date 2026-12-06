using System.ComponentModel.DataAnnotations;
using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>Purchase list row.</summary>
public class PurchaseListItem
{
    public int Id { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public DateTime PurchaseDate { get; set; }
    public int ItemCount { get; set; }
    public decimal TotalAmount { get; set; }
    public PurchaseStatus Status { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Summary cards for the purchases page.</summary>
public class PurchaseSummary
{
    public int TotalPurchases { get; set; }
    public int OrderedCount { get; set; }
    public int ReceivedCount { get; set; }
    public int CancelledCount { get; set; }
    public decimal TotalSpent { get; set; } // received purchases only
}

/// <summary>Purchase detail: header + lines + related stock transactions.</summary>
public class PurchaseDetails
{
    public Purchase Purchase { get; set; } = null!;
    public string SupplierName { get; set; } = string.Empty;
    public List<PurchaseLineItem> Items { get; set; } = new();
    public List<StockTransactionItem> StockTransactions { get; set; } = new();
}

public class PurchaseLineItem
{
    public int IngredientId { get; set; }
    public string IngredientName { get; set; } = string.Empty;
    public string? Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineTotal => Quantity * UnitCost;
}

/// <summary>Dropdown option for ingredient pickers (live cost for JS preview).</summary>
public class PurchaseIngredientPick
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
}

public interface IPurchaseService
{
    Task<PurchaseSummary> GetSummaryAsync();
    Task<(List<PurchaseListItem> Items, int TotalCount)> SearchAsync(
        string? search, string? status, int? supplierId,
        DateTime? dateFrom, DateTime? dateTo, string sort, int page, int pageSize);
    Task<PurchaseDetails?> GetDetailsAsync(int id);
    Task<Purchase?> GetByIdAsync(int id);
    Task<List<PurchaseLineItem>> GetItemsAsync(int purchaseId);
    Task<List<SupplierOption>> GetActiveSuppliersAsync();
    /// <summary>All suppliers incl. inactive - for the index filter only.</summary>
    Task<List<SupplierOption>> GetAllSuppliersAsync();
    Task<List<PurchaseIngredientPick>> GetIngredientPicksAsync();
    Task<int> CountStockTransactionsAsync(int purchaseId);

    Task<(bool Ok, string? Error, int? PurchaseId)> CreateAsync(PurchaseFormModel model);
    /// <summary>Only while Ordered.</summary>
    Task<(bool Ok, string? Error)> UpdateAsync(int id, PurchaseFormModel model);
    /// <summary>Only while Ordered -> Cancelled. Never touches stock.</summary>
    Task<(bool Ok, string? Error)> CancelAsync(int id);
    /// <summary>Only Ordered/Cancelled with zero stock transactions.</summary>
    Task<(bool Ok, string? Error)> DeleteAsync(int id);
    /// <summary>
    /// THE critical operation: Ordered -> Received + stock increase for every
    /// item, atomically. Exactly-once via row lock + status re-check.
    /// </summary>
    Task<(bool Ok, string? Error)> ReceiveAsync(int id);
}

public class SupplierOption
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
