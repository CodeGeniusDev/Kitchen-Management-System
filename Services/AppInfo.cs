namespace KitchenManagementSystem.Services;

/// <summary>Fixed display information for the semester project.</summary>
public static class AppInfo
{
    public const string BusinessName = "Kitchen Management";
    public const string CurrencySymbol = "Rs";

    public static string Money(decimal amount, string format = "N2") =>
        $"{CurrencySymbol} {amount.ToString(format)}";
}
