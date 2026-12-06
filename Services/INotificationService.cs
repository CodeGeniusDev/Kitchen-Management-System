namespace KitchenManagementSystem.Services;

/// <summary>One row in the notification bell dropdown.</summary>
public class NotificationItem
{
    public required string Icon { get; init; }
    public required string Text { get; init; }
    public required string Href { get; init; }
}

/// <summary>Everything the header bell needs, built from the SAME service
/// methods the module pages use so the numbers can never disagree.</summary>
public class NotificationCenter
{
    public int TotalCount { get; init; }
    public List<NotificationItem> Items { get; init; } = new();
    public bool CanSeePurchases { get; init; }
}

/// <summary>Header notification bell data (role-aware, cached briefly).</summary>
public interface INotificationService
{
    Task<NotificationCenter> GetAsync(bool isManager);
}
