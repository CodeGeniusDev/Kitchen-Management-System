using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Builds the bell dropdown from the same services the module pages use:
/// - low stock        -> IInventoryService.GetLowStockAsync  (all roles)
/// - pending/preparing orders -> IOrderService.GetSummaryAsync (all roles)
/// - purchases awaiting receipt -> IPurchaseService.GetSummaryAsync (Admin/Manager only)
/// Results are cached for 60s per role-band so every page load stays cheap.
/// </summary>
public class NotificationService : INotificationService
{
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(60);
    private static readonly object Gate = new();
    private static readonly Dictionary<bool, (NotificationCenter Center, DateTime ExpiresUtc)> Cache = new();

    private readonly IInventoryService _inventory;
    private readonly IOrderService _orders;
    private readonly IPurchaseService _purchases;

    public NotificationService(IInventoryService inventory, IOrderService orders, IPurchaseService purchases)
    {
        _inventory = inventory;
        _orders = orders;
        _purchases = purchases;
    }

    public async Task<NotificationCenter> GetAsync(bool isManager)
    {
        lock (Gate)
        {
            if (Cache.TryGetValue(isManager, out var hit) && hit.ExpiresUtc > DateTime.UtcNow)
                return hit.Center;
        }

        var items = new List<NotificationItem>();

        // Low stock - same list the Inventory low-stock page and sidebar use.
        var lowStock = await _inventory.GetLowStockAsync();
        if (lowStock.Count > 0)
        {
            var names = string.Join(", ", lowStock.Take(3).Select(i => i.Name));
            var more = lowStock.Count > 3 ? $" +{lowStock.Count - 3} more" : "";
            items.Add(new NotificationItem
            {
                Icon = "triangle-alert",
                Text = $"{lowStock.Count} ingredient{(lowStock.Count == 1 ? "" : "s")} low on stock ({names}{more})",
                Href = "/Inventory?stockStatus=low"
            });
        }

        // Orders waiting - Pending and Preparing are actionable for every role.
        var orderSummary = await _orders.GetSummaryAsync();
        if (orderSummary.PendingCount > 0)
        {
            items.Add(new NotificationItem
            {
                Icon = "receipt",
                Text = $"{orderSummary.PendingCount} order{(orderSummary.PendingCount == 1 ? "" : "s")} pending",
                Href = "/Orders?status=Pending"
            });
        }
        if (orderSummary.PreparingCount > 0)
        {
            items.Add(new NotificationItem
            {
                Icon = "chef-hat",
                Text = $"{orderSummary.PreparingCount} order{(orderSummary.PreparingCount == 1 ? "" : "s")} being prepared",
                Href = "/Orders?status=Preparing"
            });
        }

        // Purchases awaiting receipt - Admin/Manager only (Staff must not see this).
        if (isManager)
        {
            var purchaseSummary = await _purchases.GetSummaryAsync();
            if (purchaseSummary.OrderedCount > 0)
            {
                items.Add(new NotificationItem
                {
                    Icon = "shopping-cart",
                    Text = $"{purchaseSummary.OrderedCount} purchase{(purchaseSummary.OrderedCount == 1 ? "" : "s")} awaiting receipt",
                    Href = "/Purchases?status=Ordered"
                });
            }
        }

        var center = new NotificationCenter
        {
            TotalCount = items.Count,
            Items = items,
            CanSeePurchases = isManager
        };

        lock (Gate)
            Cache[isManager] = (center, DateTime.UtcNow + Ttl);

        return center;
    }
}
