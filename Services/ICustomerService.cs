using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>Customer list row with real order aggregates.</summary>
public class CustomerListItem
{
    public required Customer Customer { get; init; }
    public int OrderCount { get; init; }
    public decimal TotalSpent { get; init; }
    public DateTime? LastOrderDate { get; init; }
}

/// <summary>Details page model: customer + order summary + history.</summary>
public class CustomerDetails
{
    public required Customer Customer { get; init; }
    public int OrderCount { get; init; }
    public decimal TotalSpent { get; init; }
    public decimal AverageOrderValue { get; init; }
    public DateTime? LastOrderDate { get; init; }
    public List<CustomerOrderRow> Orders { get; init; } = new();
    public int OrdersTotalCount { get; init; }
    public int OrdersPage { get; init; }
    public int OrdersPageSize { get; init; } = 10;
}

/// <summary>One row in the customer's order history (read-only until Phase 10).</summary>
public class CustomerOrderRow
{
    public int Id { get; init; }
    public DateTime OrderDate { get; init; }
    public OrderStatus Status { get; init; }
    public decimal TotalAmount { get; init; }
}

/// <summary>Lightweight pick for order forms (Phase 10).</summary>
public class CustomerOption
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public string? Phone { get; init; }
}

/// <summary>Real-data summary cards for the customers index.</summary>
public class CustomerSummary
{
    public int TotalCustomers { get; init; }
    /// <summary>Schema has no active flag - every customer counts as active.</summary>
    public int ActiveCustomers { get; init; }
    public int WithOrders { get; init; }
    public int NewThisMonth { get; init; }
}

/// <summary>Customer module operations.</summary>
public interface ICustomerService
{
    Task<CustomerSummary> GetSummaryAsync();
    Task<(List<CustomerListItem> Items, int TotalCount)> SearchAsync(
        string? search, string sort, int page, int pageSize);
    Task<CustomerDetails?> GetDetailsAsync(int id, int ordersPage, int ordersPageSize);
    Task<Customer?> GetByIdAsync(int id);
    Task<(bool Ok, string? Error)> CreateAsync(CustomerFormModel model);
    Task<(bool Ok, string? Error)> UpdateAsync(int id, CustomerFormModel model);
    /// <summary>Hard delete only when the customer has no orders.</summary>
    Task<(bool Ok, string? Error, int OrderCount)> DeleteAsync(int id);
    /// <summary>All customers (schema has no active flag - everything is active).</summary>
    Task<List<CustomerOption>> GetActiveCustomersAsync();
    /// <summary>Name/phone search for quick-pick order forms (Phase 10).</summary>
    Task<List<CustomerOption>> SearchCustomersAsync(string? term, int take = 10);
}
