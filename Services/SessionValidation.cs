using System.Security.Claims;
using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Live session validation: on EVERY authenticated request we re-check the
/// user against the database (via a <=30s cache, invalidated on admin writes).
/// - user deleted or IsActive=false  -> reject principal (kicked to Login)
/// - role changed                    -> refresh claims in place (next request)
/// HTMX/AJAX requests get a clean 401 instead of an HTML redirect.
/// </summary>
public static class SessionValidation
{
    // DbContext is scoped - resolve it per request inside the event.
    public static CookieAuthenticationEvents Create() => new()
    {
        OnValidatePrincipal = async ctx =>
        {
            var db = ctx.HttpContext.RequestServices.GetRequiredService<KitchenDbContext>();
            var userIdClaim = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdClaim, out var userId) || userId <= 0)
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            // Cached fast path (<=30s); DB hit otherwise
            UserRole role;
            bool isActive;
            var cached = UserSessionCache.TryGet(userId);
            if (cached.HasValue)
            {
                (role, isActive) = cached.Value;
            }
            else
            {
                var row = await db.Users.AsNoTracking()
                    .Where(u => u.Id == userId)
                    .Select(u => new { u.Role, u.IsActive })
                    .FirstOrDefaultAsync();
                if (row == null)
                {
                    ctx.RejectPrincipal();
                    await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return;
                }
                role = row.Role;
                isActive = row.IsActive;
                UserSessionCache.Set(userId, role, isActive);
            }

            // Absolute lifetime cap: 8h from login regardless of sliding renewal
            var authTime = ctx.Principal?.FindFirst("auth_time")?.Value;
            if (long.TryParse(authTime, out var ts)
                && DateTimeOffset.UtcNow.ToUnixTimeSeconds() - ts > TimeSpan.FromHours(8).TotalSeconds)
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                MarkExpired(ctx);
                return;
            }

            // Deactivated / deleted -> kick out immediately
            if (!isActive)
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                MarkExpired(ctx);
                return;
            }

            // Role changed -> refresh claims so permissions apply on THIS request
            var cookieRole = ctx.Principal?.FindFirstValue(ClaimTypes.Role);
            if (!string.Equals(cookieRole, role.ToString(), StringComparison.Ordinal))
            {
                var identity = new ClaimsIdentity(ctx.Principal!.Identity);
                var roleClaim = identity.FindFirst(ClaimTypes.Role);
                if (roleClaim != null) identity.RemoveClaim(roleClaim);
                identity.AddClaim(new Claim(ClaimTypes.Role, role.ToString()));
                ctx.ReplacePrincipal(new ClaimsPrincipal(identity));
                ctx.ShouldRenew = true;
            }
        }
    };

    /// <summary>
    /// Marks the request as session-expired; a middleware right after
    /// UseAuthentication turns it into 401 (HTMX) or a Login redirect.
    /// </summary>
    public const string ExpiredKey = "KMS:SessionExpired";

    private static void MarkExpired(CookieValidatePrincipalContext ctx) =>
        ctx.HttpContext.Items[ExpiredKey] = true;
}
