using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.Controllers;

/// <summary>HTMX/fetch endpoint that re-renders just the bell dropdown.</summary>
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class NotificationsController : Controller
{
    private readonly INotificationService _notifications;

    public NotificationsController(INotificationService notifications) =>
        _notifications = notifications;

    [HttpGet]
    public async Task<IActionResult> Bell()
    {
        var isManager = User.IsInRole("Admin") || User.IsInRole("Manager");
        var center = await _notifications.GetAsync(isManager);
        return PartialView("~/Views/Shared/Components/NotificationBell/Default.cshtml", center);
    }
}
