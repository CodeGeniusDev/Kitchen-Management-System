using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

public interface IDashboardService
{
    Task<DashboardViewModel> GetDashboardAsync(string range, bool isManager);
}
