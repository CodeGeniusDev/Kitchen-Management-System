using System.ComponentModel.DataAnnotations;

namespace KitchenManagementSystem.Models;

/// <summary>
/// Form model for admin user create/edit.
/// Password is only required on create (or when resetting on edit).
/// </summary>
public class UserFormModel : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(100)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Username is required.")]
    [StringLength(50, MinimumLength = 3)]
    [Display(Name = "Username")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Select a role.")]
    [RegularExpression("^(" + AppRoles.Admin + "|" + AppRoles.Manager + "|" + AppRoles.Staff + ")$",
        ErrorMessage = "Select a valid role.")]
    [Display(Name = "Role")]
    public string Role { get; set; } = AppRoles.Staff;

    // Required on create; optional on edit (blank = keep current password)
    [Display(Name = "Password")]
    [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
    public string? Password { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Id == 0 && string.IsNullOrWhiteSpace(Password))
            yield return new ValidationResult("Password is required.", new[] { nameof(Password) });
    }
}

/// <summary>Model for the profile page (own details + password change).</summary>
public class ProfileViewModel
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Username")]
    public string Username { get; set; } = string.Empty; // read-only

    [Display(Name = "Role")]
    public string Role { get; set; } = string.Empty;

    [DataType(DataType.Password)]
    [Display(Name = "Current Password")]
    public string? CurrentPassword { get; set; }

    [DataType(DataType.Password)]
    [MinLength(8, ErrorMessage = "New password must be at least 8 characters.")]
    [Display(Name = "New Password")]
    public string? NewPassword { get; set; }

    [DataType(DataType.Password)]
    [Display(Name = "Confirm New Password")]
    [Compare("NewPassword", ErrorMessage = "Passwords do not match.")]
    public string? ConfirmPassword { get; set; }
}
