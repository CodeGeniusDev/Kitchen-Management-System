using KitchenManagementSystem.Data;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Global search. Parameterized EF queries only, top 5 per group,
/// minimum 2 characters. Orders/purchases match by numeric id.
/// </summary>
public class SearchService : ISearchService
{
    private const int MinLength = 2;
    private const int PerGroup = 5;
    private const int MaxQueryLength = 100;

    private readonly KitchenDbContext _db;

    public SearchService(KitchenDbContext db) => _db = db;

    public async Task<SearchResults> SearchAsync(string? query)
    {
        var q = (query ?? string.Empty).Trim();
        if (q.Length > MaxQueryLength) q = q[..MaxQueryLength];

        var results = new SearchResults { Query = q };
        if (q.Length < MinLength)
        {
            results.TooShort = true;
            return results;
        }

        // Sequential: a scoped DbContext is not thread-safe, so no Task.WhenAll.
        var groups = new List<SearchResultGroup>
        {
            await IngredientsAsync(q),
            await RecipesAsync(q),
            await CustomersAsync(q),
            await SuppliersAsync(q),
            await OrdersAsync(q),
            await PurchasesAsync(q)
        };
        results.Groups.AddRange(groups.Where(g => g.Items.Count > 0));
        return results;
    }

    private async Task<SearchResultGroup> IngredientsAsync(string q)
    {
        var rows = await _db.Ingredients.AsNoTracking()
            .Where(i => i.Name.Contains(q))
            .OrderBy(i => i.Name)
            .Take(PerGroup)
            .Select(i => new { i.Id, i.Name, Category = i.Category != null ? i.Category.Name : null })
            .ToListAsync();
        return new SearchResultGroup
        {
            Label = "Ingredients",
            Icon = "carrot",
            Items = rows.Select(r => new SearchResultItem
            {
                Title = r.Name,
                Subtitle = r.Category,
                Href = $"/Ingredients/Details/{r.Id}"
            }).ToList()
        };
    }

    private async Task<SearchResultGroup> RecipesAsync(string q)
    {
        var rows = await _db.Recipes.AsNoTracking()
            .Where(r => r.Name.Contains(q))
            .OrderBy(r => r.Name)
            .Take(PerGroup)
            .Select(r => new { r.Id, r.Name, r.Description })
            .ToListAsync();
        return new SearchResultGroup
        {
            Label = "Recipes",
            Icon = "book-open",
            Items = rows.Select(r => new SearchResultItem
            {
                Title = r.Name,
                Subtitle = r.Description is { Length: > 0 } d
                    ? (d.Length > 60 ? d[..60] + "…" : d)
                    : null,
                Href = $"/Recipes/Details/{r.Id}"
            }).ToList()
        };
    }

    private async Task<SearchResultGroup> CustomersAsync(string q)
    {
        // Name only - phone/email are never exposed in search results.
        var rows = await _db.Customers.AsNoTracking()
            .Where(c => c.Name.Contains(q))
            .OrderBy(c => c.Name)
            .Take(PerGroup)
            .Select(c => new { c.Id, c.Name })
            .ToListAsync();
        return new SearchResultGroup
        {
            Label = "Customers",
            Icon = "users",
            Items = rows.Select(r => new SearchResultItem
            {
                Title = r.Name,
                Href = $"/Customers/Details/{r.Id}"
            }).ToList()
        };
    }

    private async Task<SearchResultGroup> SuppliersAsync(string q)
    {
        var rows = await _db.Suppliers.AsNoTracking()
            .Where(s => s.Name.Contains(q))
            .OrderBy(s => s.Name)
            .Take(PerGroup)
            .Select(s => new { s.Id, s.Name })
            .ToListAsync();
        return new SearchResultGroup
        {
            Label = "Suppliers",
            Icon = "truck",
            Items = rows.Select(r => new SearchResultItem
            {
                Title = r.Name,
                // Contact details stay on the supplier module page.
                Href = $"/Suppliers/Details/{r.Id}"
            }).ToList()
        };
    }

    private async Task<SearchResultGroup> OrdersAsync(string q)
    {
        var group = new SearchResultGroup { Label = "Orders", Icon = "receipt" };
        if (!int.TryParse(q, out var id) || id <= 0) return group;

        var order = await _db.Orders.AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new { o.Id, o.OrderDate, CustomerName = o.Customer != null ? o.Customer.Name : "Walk-in" })
            .FirstOrDefaultAsync();
        if (order != null)
        {
            group.Items.Add(new SearchResultItem
            {
                Title = $"Order #{order.Id}",
                Subtitle = $"{order.CustomerName} · {order.OrderDate:dd MMM yyyy}",
                Href = $"/Orders/Details/{order.Id}"
            });
        }
        return group;
    }

    private async Task<SearchResultGroup> PurchasesAsync(string q)
    {
        var group = new SearchResultGroup { Label = "Purchases", Icon = "shopping-cart" };
        if (!int.TryParse(q, out var id) || id <= 0) return group;

        var purchase = await _db.Purchases.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new { p.Id, p.PurchaseDate, SupplierName = p.Supplier != null ? p.Supplier.Name : null })
            .FirstOrDefaultAsync();
        if (purchase != null)
        {
            group.Items.Add(new SearchResultItem
            {
                Title = $"Purchase #{purchase.Id}",
                Subtitle = $"{purchase.SupplierName ?? "—"} · {purchase.PurchaseDate:dd MMM yyyy}",
                Href = $"/Purchases/Details/{purchase.Id}"
            });
        }
        return group;
    }
}
