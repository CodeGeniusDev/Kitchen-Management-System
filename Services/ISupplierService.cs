using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>Supplier list row.</summary>
public class SupplierListItem
{
    public required Supplier Supplier { get; init; }
    public int PurchaseCount { get; init; }
    public decimal TotalPurchased { get; init; }
}

/// <summary>Details page model: supplier + purchase summary + recent purchases.</summary>
public class SupplierDetails
{
    public required Supplier Supplier { get; init; }
    public int PurchaseCount { get; init; }
    public decimal TotalPurchased { get; init; }
    public List<Purchase> RecentPurchases { get; init; } = new();
}

/// <summary>Supplier module operations.</summary>
public interface ISupplierService
{
    Task<(List<SupplierListItem> Items, int TotalCount)> SearchAsync(
        string? search, string? status, string sort, int page, int pageSize);
    Task<SupplierDetails?> GetDetailsAsync(int id);
    Task<Supplier?> GetByIdAsync(int id);
    Task<(bool Ok, string? Error)> CreateAsync(SupplierFormModel model);
    Task<(bool Ok, string? Error)> UpdateAsync(int id, SupplierFormModel model);
    Task<(bool Ok, string? Error)> SetActiveAsync(int id, bool isActive);
    /// <summary>Hard delete only when unreferenced; returns usage on failure.</summary>
    Task<(bool Ok, string? Error, int PurchaseCount)> DeleteAsync(int id);
}
