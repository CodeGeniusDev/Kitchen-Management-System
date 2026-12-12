using System.ComponentModel.DataAnnotations;

namespace KitchenManagementSystem.Models;

/// <summary>Credentials and local return path submitted by the sign-in form.</summary>
public sealed class LoginFormModel
{
    [Required(ErrorMessage = "Enter your username or email.")]
    public string EmailOrUsername { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}
