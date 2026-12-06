using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Admin user-management operations. All writes go through EF Core
/// (parameterized queries). Includes self-protection and last-admin rules.
/// </summary>
public class UserService : IUserService
{
    private readonly KitchenDbContext _db;
    private readonly IAuthService _auth;
    private const int PageSize = 10;

    public UserService(KitchenDbContext db, IAuthService auth)
    {
        _db = db;
        _auth = auth;
    }

    public async Task<(List<User> Items, int TotalCount)> SearchAsync(
        string? search, string? role, int page, int pageSize = PageSize)
    {
        var query = _db.Users.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(u => u.FullName.Contains(search) || u.Username.Contains(search) || u.Email.Contains(search));

        if (!string.IsNullOrWhiteSpace(role) && Enum.TryParse<UserRole>(role, out var r))
            query = query.Where(u => u.Role == r);

        var total = await query.CountAsync();
        var items = await query
            .OrderBy(u => u.FullName)
            .Skip((Math.Max(page, 1) - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, total);
    }

    public Task<User?> GetByIdAsync(int id) => _db.Users.FindAsync(id).AsTask();

    public async Task<(bool Ok, string? Error)> CreateAsync(UserFormModel model)
    {
        var email = model.Email.Trim();
        if (await _db.Users.AnyAsync(u => u.Username == model.Username))
            return (false, "Username is already taken.");
        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == email.ToLower()))
            return (false, "Email is already registered.");
        if (string.IsNullOrWhiteSpace(model.Password) || model.Password.Length < 8)
            return (false, "Password must be at least 8 characters.");

        var user = new User
        {
            FullName = model.FullName.Trim(),
            Username = model.Username.Trim(),
            Email = email,
            Role = Enum.Parse<UserRole>(model.Role),
            IsActive = model.IsActive,
            PasswordHash = _auth.HashPassword(model.Password)
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        UserSessionCache.Invalidate(user.Id);
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> UpdateAsync(int id, UserFormModel model, int actingUserId)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return (false, "User not found.");

        var email = model.Email.Trim();
        if (await _db.Users.AnyAsync(u => u.Username == model.Username && u.Id != id))
            return (false, "Username is already taken.");
        if (await _db.Users.AnyAsync(u => u.Id != id && u.Email.ToLower() == email.ToLower()))
            return (false, "Email is already registered.");

        var newRole = Enum.Parse<UserRole>(model.Role);
        var newActive = model.IsActive;

        // An admin cannot demote or deactivate their own account
        if (id == actingUserId && (newRole != UserRole.Admin || !newActive))
            return (false, "You cannot demote or deactivate your own account.");

        // Prevent removing the last active admin (demote or deactivate)
        if (user.Role == UserRole.Admin && user.IsActive
            && (newRole != UserRole.Admin || !newActive)
            && await CountActiveAdminsAsync() <= 1)
            return (false, "Cannot remove the last active admin.");

        user.FullName = model.FullName.Trim();
        user.Username = model.Username.Trim();
        user.Email = email;
        user.Role = newRole;
        user.IsActive = newActive;

        if (!string.IsNullOrWhiteSpace(model.Password))
        {
            if (model.Password.Length < 8) return (false, "Password must be at least 8 characters.");
            user.PasswordHash = _auth.HashPassword(model.Password);
        }

        await _db.SaveChangesAsync();
        UserSessionCache.Invalidate(user.Id);
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> SetActiveAsync(int id, bool isActive, int actingUserId)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return (false, "User not found.");

        // An admin cannot deactivate their own account
        if (id == actingUserId && !isActive)
            return (false, "You cannot deactivate your own account.");

        // Prevent removing the last active admin
        if (user.Role == UserRole.Admin && user.IsActive && !isActive
            && await CountActiveAdminsAsync() <= 1)
            return (false, "Cannot deactivate the last active admin.");

        user.IsActive = isActive;
        await _db.SaveChangesAsync();
        UserSessionCache.Invalidate(user.Id);
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> VerifyOwnCredentialAsync(int userId, string password)
    {
        var scope = $"owncred:{userId}";
        if (_auth.IsThrottled(scope))
            return (false, "Too many incorrect password attempts. Please wait a few minutes and try again.");

        var user = await _db.Users.FindAsync(userId);
        if (user == null) return (false, "User not found.");
        if (!_auth.VerifyPassword(password, user.PasswordHash))
        {
            _auth.RegisterAuthFailure(scope);
            return (false, "Current password is incorrect.");
        }

        _auth.ClearAuthFailures(scope);
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> ChangeOwnPasswordAsync(
        int userId, string currentPassword, string newPassword)
    {
        var (credOk, credErr) = await VerifyOwnCredentialAsync(userId, currentPassword);
        if (!credOk) return (false, credErr);

        var user = await _db.Users.FindAsync(userId);
        if (user == null) return (false, "User not found.");
        if (newPassword.Length < 8) return (false, "New password must be at least 8 characters.");
        // Same password rule as everywhere else: the new one must differ from the old.
        if (_auth.VerifyPassword(newPassword, user.PasswordHash))
            return (false, "New password must be different from your current password.");

        user.PasswordHash = _auth.HashPassword(newPassword);
        await _db.SaveChangesAsync();
        UserSessionCache.Invalidate(userId);
        return (true, null);
    }

    public async Task<bool> UpdateProfileAsync(int userId, string fullName, string email)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user == null) return false;
        var emailTrim = email.Trim();
        // Case-insensitive uniqueness, same rule as user create/edit.
        if (await _db.Users.AnyAsync(u => u.Id != userId && u.Email.ToLower() == emailTrim.ToLower()))
            return false;

        user.FullName = fullName.Trim();
        user.Email = emailTrim;
        await _db.SaveChangesAsync();
        UserSessionCache.Invalidate(userId);
        return true;
    }

    // Only admins with a real (non-placeholder) password hash count -
    // sample rows inserted with 'REPLACE_WITH_HASH' can never log in.
    public Task<int> CountActiveAdminsAsync() =>
        _db.Users.CountAsync(u => u.Role == UserRole.Admin && u.IsActive
                                  && u.PasswordHash != "REPLACE_WITH_HASH");
}
