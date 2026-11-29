using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Supplier CRUD. Schema has IsActive (deactivate) but NO unique constraint
/// on Name - uniqueness is not enforced. Delete is blocked while the
/// supplier has purchase records.
/// </summary>
public class SupplierService : ISupplierService
{
    private readonly KitchenDbContext _db;

    public SupplierService(KitchenDbContext db) => _db = db;

    public async Task<(List<SupplierListItem> Items, int TotalCount)> SearchAsync(
        string? search, string? status, string sort, int page, int pageSize)
    {
        var query = _db.Suppliers.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(s =>
                s.Name.Contains(search) ||
                (s.ContactPerson != null && s.ContactPerson.Contains(search)) ||
                (s.Phone != null && s.Phone.Contains(search)) ||
                (s.Email != null && s.Email.Contains(search)));
        }

        query = status switch
        {
            "active" => query.Where(s => s.IsActive),
            "inactive" => query.Where(s => !s.IsActive),
            _ => query
        };

        var total = await query.CountAsync();

        // Purchase aggregates per supplier (real data)
        var purchaseStats = await _db.Purchases
            .GroupBy(p => p.SupplierId)
            .Select(g => new { SupplierId = g.Key, Count = g.Count(), Total = g.Sum(x => x.TotalAmount) })
            .ToDictionaryAsync(x => x.SupplierId);

        var all = await query.OrderBy(s => s.Name).ToListAsync();
        var sorted = sort switch
        {
            "name_desc" => all.OrderByDescending(s => s.Name).ToList(),
            "purchases" => all.OrderBy(s => purchaseStats.GetValueOrDefault(s.Id)?.Count ?? 0).ToList(),
            "purchases_desc" => all.OrderByDescending(s => purchaseStats.GetValueOrDefault(s.Id)?.Count ?? 0).ToList(),
            _ => all
        };

        var items = sorted
            .Skip((Math.Max(page, 1) - 1) * pageSize)
            .Take(pageSize)
            .Select(s =>
            {
                var st = purchaseStats.GetValueOrDefault(s.Id);
                return new SupplierListItem
                {
                    Supplier = s,
                    PurchaseCount = st?.Count ?? 0,
                    TotalPurchased = st?.Total ?? 0m
                };
            })
            .ToList();

        return (items, total);
    }

    public async Task<SupplierDetails?> GetDetailsAsync(int id)
    {
        var supplier = await _db.Suppliers.FindAsync(id);
        if (supplier == null) return null;

        var purchases = await _db.Purchases
            .Where(p => p.SupplierId == id)
            .OrderByDescending(p => p.PurchaseDate)
            .Take(10)
            .ToListAsync();

        return new SupplierDetails
        {
            Supplier = supplier,
            PurchaseCount = await _db.Purchases.CountAsync(p => p.SupplierId == id),
            TotalPurchased = await _db.Purchases
                .Where(p => p.SupplierId == id).SumAsync(p => (decimal?)p.TotalAmount) ?? 0m,
            RecentPurchases = purchases
        };
    }

    public Task<Supplier?> GetByIdAsync(int id) => _db.Suppliers.FindAsync(id).AsTask();

    public async Task<(bool Ok, string? Error)> CreateAsync(SupplierFormModel model)
    {
        _db.Suppliers.Add(Map(model, new Supplier()));
        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> UpdateAsync(int id, SupplierFormModel model)
    {
        var supplier = await _db.Suppliers.FindAsync(id);
        if (supplier == null) return (false, "Supplier not found.");

        Map(model, supplier);
        try
        {
            await _db.SaveChangesAsync();
            return (true, null);
        }
        catch (DbUpdateException)
        {
            return (false, "Could not save the supplier. Please try again.");
        }
    }

    public async Task<(bool Ok, string? Error)> SetActiveAsync(int id, bool isActive)
    {
        var supplier = await _db.Suppliers.FindAsync(id);
        if (supplier == null) return (false, "Supplier not found.");

        supplier.IsActive = isActive;
        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(bool Ok, string? Error, int PurchaseCount)> DeleteAsync(int id)
    {
        var supplier = await _db.Suppliers.FindAsync(id);
        if (supplier == null) return (false, "Supplier not found.", 0);

        var purchaseCount = await _db.Purchases.CountAsync(p => p.SupplierId == id);
        if (purchaseCount > 0)
            return (false,
                $"'{supplier.Name}' has {purchaseCount} purchase record(s) and cannot be deleted. Deactivate it instead.",
                purchaseCount);

        _db.Suppliers.Remove(supplier);
        try
        {
            await _db.SaveChangesAsync();
            return (true, null, 0);
        }
        catch (DbUpdateException)
        {
            return (false, $"Could not delete '{supplier.Name}' because it is still referenced by other records.", purchaseCount);
        }
    }

    private static Supplier Map(SupplierFormModel m, Supplier s)
    {
        s.Name = m.Name.Trim();
        s.ContactPerson = NullIfEmpty(m.ContactPerson);
        s.Phone = NullIfEmpty(m.Phone);
        s.Email = NullIfEmpty(m.Email);
        s.Address = NullIfEmpty(m.Address);
        s.IsActive = m.IsActive;
        return s;
    }

    private static string? NullIfEmpty(string? v) =>
        string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
