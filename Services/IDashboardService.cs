using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>Loads dashboard summaries without exposing manager-only figures to Staff.</summary>
public interface IDashboardService
{
    Task<DashboardViewModel> GetDashboardAsync(string range, bool isManager);
}
