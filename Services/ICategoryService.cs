using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>Category management operations.</summary>
public interface ICategoryService
{
    Task<(List<CategoryListItem> Items, int TotalCount)> SearchAsync(
        string? search, string sort, int page, int pageSize);
    Task<Category?> GetByIdAsync(int id);
    Task<Category?> GetWithIngredientsAsync(int id);
    Task<int> CountIngredientsAsync(int categoryId);
    Task<(bool Ok, string? Error)> CreateAsync(CategoryFormModel model);
    Task<(bool Ok, string? Error)> UpdateAsync(int id, CategoryFormModel model);
    /// <summary>Returns (true, null) on delete; (false, error) if category is in use.</summary>
    Task<(bool Ok, string? Error)> DeleteAsync(int id);
}
