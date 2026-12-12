using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Customer CRUD + order-aggregate reads.
///
/// SCHEMA REALITY: Customers has no IsActive flag, no UNIQUE constraints and
/// no CreatedAt timestamp. Consequences:
///  - no deactivate/reactivate (nothing to flip)
///  - no server-side duplicate check (schema allows duplicates)
///  - "new this month" is not derivable - summary exposes "no orders yet"
///    instead (honest metric from real data)
/// Delete is blocked while Orders reference the customer.
/// </summary>
public class CustomerService : ICustomerService
{
    private readonly KitchenDbContext _db;

    public CustomerService(KitchenDbContext db) => _db = db;

    // ---------------------------------------------------------
    // READS
    // ---------------------------------------------------------

    public async Task<CustomerSummary> GetSummaryAsync()
    {
        var total = await _db.Customers.CountAsync();
        var withOrders = await _db.Customers
            .CountAsync(c => _db.Orders.Any(o => o.CustomerId == c.Id));
        // Customers has no CreatedAt column - "new this month" is not
        // derivable from schema. We surface customers whose most recent
        // order is this month? That is "active this month", not "new".
        // Honest value: customers with NO orders yet = "new/unserved".
        var unserved = await _db.Customers
            .CountAsync(c => !_db.Orders.Any(o => o.CustomerId == c.Id));

        return new CustomerSummary
        {
            TotalCustomers = total,
            ActiveCustomers = total, // no active flag in schema
            WithOrders = withOrders,
            NewThisMonth = unserved // relabeled in UI as "No orders yet"
        };
    }

    /// <summary>Per-customer order aggregates as a grouped subquery.</summary>
    private IQueryable<OrderAgg> OrderAggs() =>
        _db.Orders
            .Where(o => o.CustomerId != null)
            .GroupBy(o => o.CustomerId)
            .Select(g => new OrderAgg
            {
                CustomerId = g.Key,
                OrderCount = g.Count(),
                // Spending = Completed orders only (OrderMetrics revenue rule).
                TotalSpent = g.Where(x => x.Status == OrderStatus.Completed).Sum(x => (decimal?)x.TotalAmount) ?? 0m,
                LastOrderDate = g.Max(x => (DateTime?)x.OrderDate)
            });

    private sealed class OrderAgg
    {
        public int? CustomerId { get; init; }
        public int OrderCount { get; init; }
        public decimal TotalSpent { get; init; }
        public DateTime? LastOrderDate { get; init; }
    }

    public async Task<(List<CustomerListItem> Items, int TotalCount)> SearchAsync(
        string? search, string sort, int page, int pageSize)
    {
        // LEFT JOIN customers -> order aggregates; missing orders = NULL ->
        // coalesced with ?? after materialization (EF cannot translate a
        // conditional on the joined entity).
        var query =
            from c in _db.Customers
            join a in OrderAggs() on (int?)c.Id equals a.CustomerId into aj
            from a in aj.DefaultIfEmpty()
            select new
            {
                C = c,
                OrderCount = (int?)a.OrderCount,
                TotalSpent = (decimal?)a.TotalSpent,
                LastOrderDate = a.LastOrderDate
            };

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(x => x.C.Name.Contains(search)
                || (x.C.Phone != null && x.C.Phone.Contains(search))
                || (x.C.Email != null && x.C.Email.Contains(search)));

        var total = await query.CountAsync();

        query = sort switch
        {
            "name_desc" => query.OrderByDescending(x => x.C.Name),
            "spent" => query.OrderBy(x => x.TotalSpent ?? 0m),
            "spent_desc" => query.OrderByDescending(x => x.TotalSpent ?? 0m),
            "orders" => query.OrderBy(x => x.OrderCount ?? 0),
            "orders_desc" => query.OrderByDescending(x => x.OrderCount ?? 0),
            "lastorder" => query.OrderBy(x => x.LastOrderDate ?? DateTime.MinValue),
            "lastorder_desc" => query.OrderByDescending(x => x.LastOrderDate ?? DateTime.MinValue),
            _ => query.OrderBy(x => x.C.Name)
        };

        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        var items = rows.Select(x => new CustomerListItem
        {
            Customer = x.C,
            OrderCount = x.OrderCount ?? 0,
            TotalSpent = x.TotalSpent ?? 0m,
            LastOrderDate = x.LastOrderDate
        }).ToList();

        return (items, total);
    }

    public async Task<CustomerDetails?> GetDetailsAsync(int id, int ordersPage, int ordersPageSize)
    {
        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == id);
        if (customer == null) return null;

        var agg = await _db.Orders
            .Where(o => o.CustomerId == id)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                // Spending + average = Completed orders only (OrderMetrics).
                CompletedCount = g.Count(o => o.Status == OrderStatus.Completed),
                Total = g.Where(o => o.Status == OrderStatus.Completed)
                         .Sum(o => (decimal?)o.TotalAmount) ?? 0m,
                Last = g.Max(o => (DateTime?)o.OrderDate)
            }).FirstOrDefaultAsync();

        var orderQuery = _db.Orders
            .Where(o => o.CustomerId == id)
            .OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.Id);

        var ordersTotal = await orderQuery.CountAsync();
        var orders = await orderQuery
            .Skip((ordersPage - 1) * ordersPageSize).Take(ordersPageSize)
            .Select(o => new CustomerOrderRow
            {
                Id = o.Id,
                OrderDate = o.OrderDate,
                Status = o.Status,
                TotalAmount = o.TotalAmount
            }).ToListAsync();

        var count = agg?.Count ?? 0;
        var completedCount = agg?.CompletedCount ?? 0;
        return new CustomerDetails
        {
            Customer = customer,
            OrderCount = count,
            TotalSpent = agg?.Total ?? 0m,
            AverageOrderValue = completedCount > 0 ? (agg?.Total ?? 0m) / completedCount : 0m,
            LastOrderDate = agg?.Last,
            Orders = orders,
            OrdersTotalCount = ordersTotal,
            OrdersPage = ordersPage,
            OrdersPageSize = ordersPageSize
        };
    }

    public Task<Customer?> GetByIdAsync(int id) =>
        _db.Customers.FirstOrDefaultAsync(c => c.Id == id);

    // ---------------------------------------------------------
    // WRITES
    // ---------------------------------------------------------

    public async Task<(bool Ok, string? Error)> CreateAsync(CustomerFormModel model)
    {
        var validation = ValidateModel(model);
        if (validation != null) return (false, validation);

        _db.Customers.Add(Map(model, new Customer()));
        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> UpdateAsync(int id, CustomerFormModel model)
    {
        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == id);
        if (customer == null) return (false, "Customer not found.");

        var validation = ValidateModel(model);
        if (validation != null) return (false, validation);

        Map(model, customer);
        await _db.SaveChangesAsync();
        return (true, null);
    }

    /// <summary>Hard delete only when the customer has zero orders.</summary>
    public async Task<(bool Ok, string? Error, int OrderCount)> DeleteAsync(int id)
    {
        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == id);
        if (customer == null) return (false, "Customer not found.", 0);

        var orderCount = await _db.Orders.CountAsync(o => o.CustomerId == id);
        if (orderCount > 0)
            return (false,
                $"Cannot delete: this customer has {orderCount} order(s). Customers with order history cannot be removed.",
                orderCount);

        _db.Customers.Remove(customer);
        await _db.SaveChangesAsync();
        return (true, null, 0);
    }

    // ---------------------------------------------------------
    // Phase 10 helpers
    // ---------------------------------------------------------

    public async Task<List<CustomerOption>> GetActiveCustomersAsync() =>
        await _db.Customers.OrderBy(c => c.Name)
            .Select(c => new CustomerOption { Id = c.Id, Name = c.Name, Phone = c.Phone })
            .ToListAsync();

    public async Task<List<CustomerOption>> SearchCustomersAsync(string? term, int take = 10)
    {
        var q = _db.Customers.AsQueryable();
        if (!string.IsNullOrWhiteSpace(term))
            q = q.Where(c => c.Name.Contains(term)
                || (c.Phone != null && c.Phone.Contains(term)));
        return await q.OrderBy(c => c.Name).Take(take)
            .Select(c => new CustomerOption { Id = c.Id, Name = c.Name, Phone = c.Phone })
            .ToListAsync();
    }

    // ---------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------

    private static string? ValidateModel(CustomerFormModel model)
    {
        var name = model.Name?.Trim();
        if (string.IsNullOrEmpty(name)) return "Customer name is required.";
        if (name.Length > 150) return "Name cannot exceed 150 characters.";
        if (model.Phone != null && model.Phone.Trim().Length > 30)
            return "Phone cannot exceed 30 characters.";
        if (model.Phone != null && model.Phone.Trim().Length > 0
            && !System.Text.RegularExpressions.Regex.IsMatch(model.Phone.Trim(), @"^[+()\-\s\d]{5,30}$"))
            return "Enter a valid phone number.";
        if (model.Email != null && model.Email.Trim().Length > 150)
            return "Email cannot exceed 150 characters.";
        if (model.Email != null && model.Email.Trim().Length > 0
            && !System.Text.RegularExpressions.Regex.IsMatch(model.Email.Trim(),
                @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            return "Enter a valid email address.";
        return null;
    }

    private static Customer Map(CustomerFormModel m, Customer c)
    {
        c.Name = m.Name.Trim();
        c.Phone = string.IsNullOrWhiteSpace(m.Phone) ? null : m.Phone.Trim();
        c.Email = string.IsNullOrWhiteSpace(m.Email) ? null : m.Email.Trim();
        c.Address = string.IsNullOrWhiteSpace(m.Address) ? null : m.Address.Trim();
        return c;
    }
}
