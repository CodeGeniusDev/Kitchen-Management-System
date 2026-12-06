using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>Authentication operations: credential check + password hashing.</summary>
public interface IAuthService
{
    /// <summary>Returns the user if credentials are valid, active and not locked out; otherwise null.</summary>
    Task<User?> ValidateCredentialsAsync(string emailOrUsername, string password);

    string HashPassword(string password);
    bool VerifyPassword(string password, string hash);

    /// <summary>
    /// Wrong-current-password throttling, same policy as login lockout
    /// (5 failures -> 5 minute lock). Scoped per purpose, e.g. "pwdchange:42".
    /// </summary>
    bool IsThrottled(string scope);
    void RegisterAuthFailure(string scope);
    void ClearAuthFailures(string scope);
}
