namespace KitchenManagementSystem.Models;

/// <summary>Request identifier shown by the friendly error page.</summary>
public class ErrorViewModel
{
    public string? RequestId { get; set; }

    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
