using System.Linq.Expressions;
using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Services;

/// <summary>
/// THE single place defining what counts as revenue.
///
/// REVENUE = orders with Status == Completed ONLY.
/// Pending + Preparing = "in pipeline" (shown separately, never revenue).
/// Cancelled = never revenue.
///
/// Every service/dashboard query MUST use these expressions/methods instead
/// of hand-writing status comparisons, so the rule can never drift.
/// </summary>
public static class OrderMetrics
{
    /// <summary>EF-translatable filter: order counts as revenue.</summary>
    public static readonly Expression<Func<Order, bool>> RevenueFilter =
        o => o.Status == OrderStatus.Completed;

    /// <summary>EF-translatable filter: order is in the pipeline (not yet completed, not cancelled).</summary>
    public static readonly Expression<Func<Order, bool>> InPipelineFilter =
        o => o.Status == OrderStatus.Pending || o.Status == OrderStatus.Preparing;

    /// <summary>EF-translatable filter: order is not cancelled.</summary>
    public static readonly Expression<Func<Order, bool>> NotCancelledFilter =
        o => o.Status != OrderStatus.Cancelled;

    /// <summary>In-memory check (for already-materialized rows).</summary>
    public static bool IsRevenue(OrderStatus s) => s == OrderStatus.Completed;

    /// <summary>In-memory check.</summary>
    public static bool IsInPipeline(OrderStatus s) =>
        s == OrderStatus.Pending || s == OrderStatus.Preparing;

    /// <summary>Top-recipe sales count non-cancelled orders (Pending+Preparing+Completed).</summary>
    public static readonly Expression<Func<Order, bool>> SellableFilter = NotCancelledFilter;
}
