namespace KitchenManagementSystem.Models;

/// <summary>
/// One row of the AppSettings key/value table (Database/06_AppSettings.sql).
/// Only whitelisted keys are ever read or written - see AppSettingsService.
/// </summary>
public class AppSetting
{
    public string SettingKey { get; set; } = string.Empty;
    public string SettingValue { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
