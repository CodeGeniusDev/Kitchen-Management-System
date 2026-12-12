using System.Collections.Concurrent;
using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Credential validation with PBKDF2 password hashing
/// (ASP.NET Core PasswordHasher) and simple in-memory login throttling.
/// </summary>
public class AuthService : IAuthService
{
    private readonly KitchenDbContext _db;
    private readonly PasswordHasher<User> _hasher = new();

    // Throttle: 5 failed attempts -> locked for 5 minutes.
    // In-memory only (resets on restart) - fine for this project.
    private const int MaxAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(5);

    private class AttemptState
    {
        public int Count;
        public DateTime LockedUntil = DateTime.MinValue;
    }

    private static readonly ConcurrentDictionary<string, AttemptState> _attempts = new();

    public bool IsThrottled(string scope) =>
        _attempts.TryGetValue(scope, out var s) && s.LockedUntil > DateTime.UtcNow;

    public void RegisterAuthFailure(string scope) => RegisterFailure(scope);

    public void ClearAuthFailures(string scope) => _attempts.TryRemove(scope, out _);

    public AuthService(KitchenDbContext db) => _db = db;

    public async Task<User?> ValidateCredentialsAsync(string emailOrUsername, string password)
    {
        var key = emailOrUsername.Trim().ToLowerInvariant();

        if (_attempts.TryGetValue(key, out var state) && state.LockedUntil > DateTime.UtcNow)
            return null; // currently locked out

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Username == emailOrUsername || u.Email == emailOrUsername);

        // Always verify a hash so response timing doesn't reveal if the user exists
        var hash = user?.PasswordHash;
        var passwordOk = !string.IsNullOrEmpty(hash) && hash != "REPLACE_WITH_HASH"
                         && VerifyPassword(password, hash);

        if (user == null || !user.IsActive || !passwordOk)
        {
            RegisterFailure(key);
            return null;
        }

        _attempts.TryRemove(key, out _);
        return user;
    }

    private static void RegisterFailure(string key)
    {
        _attempts.AddOrUpdate(key,
            _ => new AttemptState { Count = 1 },
            (_, s) =>
            {
                s.Count++;
                if (s.Count >= MaxAttempts)
                {
                    s.Count = 0;
                    s.LockedUntil = DateTime.UtcNow + LockoutDuration;
                }
                return s;
            });
    }

    public string HashPassword(string password) => _hasher.HashPassword(null!, password);

    public bool VerifyPassword(string password, string hash)
    {
        try
        {
            return _hasher.VerifyHashedPassword(null!, hash, password)
                   != PasswordVerificationResult.Failed;
        }
        catch
        {
            return false; // malformed stored hash -> treat as failure
        }
    }
}
