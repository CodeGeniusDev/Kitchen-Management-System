using System.ComponentModel.DataAnnotations;

namespace KitchenManagementSystem.Models;

/// <summary>Dedicated change-password form (Settings > Security).</summary>
public class ChangePasswordFormModel
{
    [Required(ErrorMessage = "Current password is required.")]
    [DataType(DataType.Password)]
    [Display(Name = "Current Password")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "New password is required.")]
    [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
    [DataType(DataType.Password)]
    [Display(Name = "New Password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm the new password.")]
    [DataType(DataType.Password)]
    [Compare("NewPassword", ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm New Password")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}

/// <summary>Admin application settings form.</summary>
public class AppSettingsFormModel
{
    [Required(ErrorMessage = "Business name is required.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Business name must be 2-50 characters.")]
    [Display(Name = "Business Name")]
    public string BusinessName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Currency symbol is required.")]
    [StringLength(5, MinimumLength = 1, ErrorMessage = "Currency symbol must be 1-5 characters.")]
    [Display(Name = "Currency Symbol")]
    public string CurrencySymbol { get; set; } = string.Empty;
}

/// <summary>Read-only account information for Settings > Account.</summary>
public class AccountInfoViewModel
{
    public required string FullName { get; init; }
    public required string Username { get; init; }
    public required string Email { get; init; }
    public required string Role { get; init; }
    public DateTime CreatedAt { get; init; }
}
