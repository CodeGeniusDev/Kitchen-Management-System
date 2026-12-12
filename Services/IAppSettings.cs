namespace KitchenManagementSystem.Services;

/// <summary>Resolved application settings snapshot (never null, safe defaults).</summary>
public sealed record AppSettingsSnapshot(string BusinessName, string CurrencySymbol)
{
    /// <summary>Central money formatter - the ONLY place currency is applied.</summary>
    public string Money(decimal amount, string format = "N2") =>
        $"{CurrencySymbol} {amount.ToString(format)}";
}

/// <summary>
/// Application-wide settings (business name, currency symbol).
/// Values come from the AppSettings table through a short-lived cache and
/// always fall back to safe defaults - the app must never crash if the
/// table is missing or the database is unreachable.
/// </summary>
public interface IAppSettings
{
    bool IsPersistentStorageAvailable { get; }
    Task<AppSettingsSnapshot> GetAsync();

    /// <summary>Admin-only save. Keys are a fixed whitelist; values validated.</summary>
    Task<(bool Ok, string? Error)> SaveAsync(string businessName, string currencySymbol);
}
