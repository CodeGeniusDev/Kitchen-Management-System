using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace KitchenManagementSystem.Services;

/// <summary>
/// AppSettings implementation. Whitelisted keys only, server-side value
/// validation, 30-second shared cache invalidated immediately on save,
/// and safe defaults whenever a row is missing or the DB is unreachable.
/// </summary>
public class AppSettingsService : IAppSettings
{
    public const string KeyBusinessName = "BusinessName";
    public const string KeyCurrencySymbol = "CurrencySymbol";

    private static readonly AppSettingsSnapshot Defaults =
        new("Kitchen Management", "Rs");

    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);
    private static readonly object Gate = new();
    private static AppSettingsSnapshot? _cached;
    private static DateTime _cacheExpiresUtc = DateTime.MinValue;
    private static int _fallbackWarningLogged;
    private static volatile bool _persistentStorageAvailable = true;

    private readonly KitchenDbContext _db;
    private readonly ILogger<AppSettingsService> _logger;

    public AppSettingsService(KitchenDbContext db, ILogger<AppSettingsService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public bool IsPersistentStorageAvailable => _persistentStorageAvailable;

    public async Task<AppSettingsSnapshot> GetAsync()
    {
        lock (Gate)
        {
            if (_cached != null && DateTime.UtcNow < _cacheExpiresUtc)
                return _cached;
        }

        AppSettingsSnapshot snapshot;
        try
        {
            var rows = await _db.AppSettings.AsNoTracking().ToListAsync();
            snapshot = Build(rows);
        }
        catch (Exception ex)
        {
            // Keep the defaults cached until the process restarts. In particular,
            // avoid issuing the same failing query (and logging it) on every request.
            if (Interlocked.Exchange(ref _fallbackWarningLogged, 1) == 0)
                _logger.LogWarning(ex, "AppSettings storage is unavailable; using default business name and currency.");
            lock (Gate)
            {
                _persistentStorageAvailable = false;
                _cached = Defaults;
                _cacheExpiresUtc = DateTime.MaxValue;
                return Defaults;
            }
        }

        lock (Gate)
        {
            _cached = snapshot;
            _cacheExpiresUtc = DateTime.UtcNow + CacheTtl;
            _persistentStorageAvailable = true;
            return snapshot;
        }
    }

    public async Task<(bool Ok, string? Error)> SaveAsync(string businessName, string currencySymbol)
    {
        var name = (businessName ?? string.Empty).Trim();
        var currency = (currencySymbol ?? string.Empty).Trim();

        if (name.Length < 2 || name.Length > 50 || HasControlChars(name))
            return (false, "Business name must be 2-50 characters with no control characters.");
        if (currency.Length < 1 || currency.Length > 5 || HasControlChars(currency))
            return (false, "Currency symbol must be 1-5 characters with no control characters.");

        try
        {
            await UpsertAsync(KeyBusinessName, name);
            await UpsertAsync(KeyCurrencySymbol, currency);
        }
        catch
        {
            return (false, "Could not save settings. Please try again.");
        }

        // Apply on the NEXT request without restart.
        var snapshot = new AppSettingsSnapshot(name, currency);
        lock (Gate)
        {
            _cached = snapshot;
            _cacheExpiresUtc = DateTime.UtcNow + CacheTtl;
        }
        return (true, null);
    }

    private async Task UpsertAsync(string key, string value)
    {
        var row = await _db.AppSettings.FindAsync(key);
        if (row == null)
            _db.AppSettings.Add(new AppSetting { SettingKey = key, SettingValue = value });
        else
            row.SettingValue = value;
        await _db.SaveChangesAsync();
    }

    private static AppSettingsSnapshot Build(List<AppSetting> rows)
    {
        string? Get(string key) =>
            rows.FirstOrDefault(r => r.SettingKey == key)?.SettingValue;

        var name = Get(KeyBusinessName);
        var currency = Get(KeyCurrencySymbol);

        // Missing/invalid rows fall back per-key to the safe defaults.
        if (string.IsNullOrWhiteSpace(name) || name.Length > 50 || HasControlChars(name))
            name = Defaults.BusinessName;
        if (string.IsNullOrWhiteSpace(currency) || currency.Length > 5 || HasControlChars(currency))
            currency = Defaults.CurrencySymbol;

        return new AppSettingsSnapshot(name.Trim(), currency.Trim());
    }

    private static bool HasControlChars(string s) =>
        s.Any(c => char.IsControl(c));
}
