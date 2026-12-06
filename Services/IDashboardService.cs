using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>
/// All dashboard aggregates. Role-aware: when isManager=false the service
/// never queries revenue/purchase/supplier/customer money figures.
/// </summary>
public interface IDashboardService
{
    Task<DashboardViewModel> GetDashboardAsync(string range, DateTime? from, DateTime? to, bool isManager);
}
