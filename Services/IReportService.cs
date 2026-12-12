using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>
/// All report queries. Numbers must never drift from module pages/dashboard:
/// revenue = OrderMetrics (Completed only), purchase totals are line-based,
/// stock signs follow the Inventory service movement rules.
/// isManager=false strips every money value server-side (Staff reports).
/// </summary>
public interface IReportService
{
    // Paged views (range already resolved by caller via ReportPresets.Resolve)
    Task<InventoryReport> GetInventoryReportAsync(ReportFilter f, bool isManager, bool isPrint);
    Task<PurchaseReport> GetPurchaseReportAsync(ReportFilter f, ReportRange range, bool isPrint);
    Task<OrderReport> GetOrderReportAsync(ReportFilter f, ReportRange range, bool isPrint);
    Task<StockMovementReport> GetStockInReportAsync(ReportFilter f, ReportRange range, bool isManager, bool isPrint);
    Task<StockMovementReport> GetStockOutReportAsync(ReportFilter f, ReportRange range, bool isPrint);

    // CSV exports - ALL filtered rows (up to ExportRowLimit), streamed
    IAsyncEnumerable<InventoryReportRow> ExportInventoryAsync(ReportFilter f, bool isManager);
    IAsyncEnumerable<PurchaseReportRow> ExportPurchasesAsync(ReportFilter f, ReportRange range);
    IAsyncEnumerable<OrderReportRow> ExportOrdersAsync(ReportFilter f, ReportRange range);
    IAsyncEnumerable<StockMovementReportRow> ExportStockInAsync(ReportFilter f, ReportRange range, bool isManager);
    IAsyncEnumerable<StockMovementReportRow> ExportStockOutAsync(ReportFilter f, ReportRange range);
}
