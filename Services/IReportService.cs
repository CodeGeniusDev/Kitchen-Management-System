using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>Read-only report queries with shared revenue, purchase-total, and Staff data rules.</summary>
public interface IReportService
{
    Task<InventoryReport> GetInventoryReportAsync(ReportFilter filter, bool isManager, bool isPrint);
    Task<PurchaseReport> GetPurchaseReportAsync(ReportFilter filter, ReportRange range, bool isPrint);
    Task<OrderReport> GetOrderReportAsync(ReportFilter filter, ReportRange range, bool isPrint);
}
