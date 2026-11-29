using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>Authentication operations: credential check + password hashing.</summary>
public interface IAuthService
{
    /// <summary>Returns the user if credentials are valid, active and not locked out; otherwise null.</summary>
    Task<User?> ValidateCredentialsAsync(string emailOrUsername, string password);

    string HashPassword(string password);
    bool VerifyPassword(string password, string hash);
}
