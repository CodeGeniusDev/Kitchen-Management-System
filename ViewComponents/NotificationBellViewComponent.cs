using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.ViewComponents;

/// <summary>Header notification bell - real counts from NotificationService.</summary>
public class NotificationBellViewComponent : ViewComponent
{
    private readonly INotificationService _notifications;

    public NotificationBellViewComponent(INotificationService notifications) =>
        _notifications = notifications;

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var isManager = User.IsInRole("Admin") || User.IsInRole("Manager");
        var center = await _notifications.GetAsync(isManager);
        return View(center);
    }
}
