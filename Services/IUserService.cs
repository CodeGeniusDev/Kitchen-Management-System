using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>User management operations (admin area).</summary>
public interface IUserService
{
    Task<(List<User> Items, int TotalCount)> SearchAsync(string? search, string? role, int page, int pageSize);
    Task<User?> GetByIdAsync(int id);
    Task<(bool Ok, string? Error)> CreateAsync(UserFormModel model);
    Task<(bool Ok, string? Error)> UpdateAsync(int id, UserFormModel model, int actingUserId);
    Task<(bool Ok, string? Error)> SetActiveAsync(int id, bool isActive, int actingUserId);
    Task<(bool Ok, string? Error)> ChangeOwnPasswordAsync(int userId, string currentPassword, string newPassword);
    Task<bool> UpdateProfileAsync(int userId, string fullName, string email);
    Task<int> CountActiveAdminsAsync();
}
