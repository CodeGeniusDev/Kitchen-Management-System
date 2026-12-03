using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Tiny in-memory cache (max ~30s) of user security state used by
/// CookieAuthenticationEvents.OnValidatePrincipal for live session checks.
/// Invalidated immediately when an admin edits/deactivates a user.
/// No schema change - purely in-process.
/// </summary>
public static class UserSessionCache
{
    private sealed class Entry
    {
        public required UserRole Role { get; init; }
        public required bool IsActive { get; init; }
        public required DateTime ExpiresAt { get; init; }
    }

    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(30);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Entry> _cache = new();

    /// <summary>Returns null when not cached/expired; caller then hits the DB.</summary>
    public static (UserRole Role, bool IsActive)? TryGet(int userId)
    {
        if (_cache.TryGetValue(userId, out var e) && e.ExpiresAt > DateTime.UtcNow)
            return (e.Role, e.IsActive);
        return null;
    }

    public static void Set(int userId, UserRole role, bool isActive) =>
        _cache[userId] = new Entry
        {
            Role = role,
            IsActive = isActive,
            ExpiresAt = DateTime.UtcNow + Ttl
        };

    /// <summary>Call after any admin write (edit/deactivate/role change).</summary>
    public static void Invalidate(int userId) => _cache.TryRemove(userId, out _);
}
