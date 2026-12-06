namespace KitchenManagementSystem.Models;

/// <summary>
/// Shared filter state for every report. Bound from GET query string so a
/// report URL is bookmarkable and filters survive pagination/print/export.
/// </summary>
public class ReportFilter
{
    /// <summary>today | week | month | year | custom</summary>
    public string Preset { get; set; } = "month";
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }

    public string? Search { get; set; }
    public string? Status { get; set; }
    public int? CategoryId { get; set; }
    public int? CustomerId { get; set; }
    public int? SupplierId { get; set; }
    public int? IngredientId { get; set; }
    public string? StockStatus { get; set; }   // instock | low | out
    public string? Source { get; set; }        // purchase | adjustment | restore (stock-in)
    public string? Reason { get; set; }        // order | wastage | adjustment | manual (stock-out)

    public string Sort { get; set; } = "date_desc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;

    /// <summary>
    /// Query string preserving every active filter - used by pagination,
    /// print and export links so filters survive navigation.
    /// </summary>
    public string ToQueryString(int? page = null, int? pageSize = null,
        string? sort = null, bool print = false, string? preset = null)
    {
        var parts = new List<string>();
        void Add(string key, object? val)
        {
            if (val == null) return;
            var s = val.ToString();
            if (string.IsNullOrEmpty(s)) return;
            parts.Add($"{key}={Uri.EscapeDataString(s)}");
        }
        var p = preset ?? Preset;
        if (p != "month") Add("preset", p);
        Add("from", From?.ToString("yyyy-MM-dd"));
        Add("to", To?.ToString("yyyy-MM-dd"));
        Add("search", Search);
        Add("status", Status);
        Add("categoryId", CategoryId);
        Add("customerId", CustomerId);
        Add("supplierId", SupplierId);
        Add("ingredientId", IngredientId);
        Add("stockStatus", StockStatus);
        Add("source", Source);
        Add("reason", Reason);
        Add("sort", sort ?? Sort);
        Add("page", page ?? Page);
        Add("pageSize", pageSize ?? PageSize);
        if (print) parts.Add("print=true");
        return string.Join("&", parts);
    }

    /// <summary>Active filters as key/value pairs (for hidden form inputs).</summary>
    public IEnumerable<KeyValuePair<string, string>> ToPairs()
    {
        string? S(string? v) => string.IsNullOrEmpty(v) ? null : v;
        if (Preset != "month") yield return new("preset", Preset);
        if (From.HasValue) yield return new("from", From.Value.ToString("yyyy-MM-dd"));
        if (To.HasValue) yield return new("to", To.Value.ToString("yyyy-MM-dd"));
        if (S(Search) is { } search) yield return new("search", search);
        if (S(Status) is { } status) yield return new("status", status);
        if (CategoryId.HasValue) yield return new("categoryId", CategoryId.Value.ToString());
        if (CustomerId.HasValue) yield return new("customerId", CustomerId.Value.ToString());
        if (SupplierId.HasValue) yield return new("supplierId", SupplierId.Value.ToString());
        if (IngredientId.HasValue) yield return new("ingredientId", IngredientId.Value.ToString());
        if (S(StockStatus) is { } ss) yield return new("stockStatus", ss);
        if (S(Source) is { } src) yield return new("source", src);
        if (S(Reason) is { } rs) yield return new("reason", rs);
    }

    /// <summary>Human-readable list of active filters for the report footer.</summary>
    public string FiltersSummary()
    {
        var parts = new List<string> { $"Preset: {Preset}" };
        if (From.HasValue || To.HasValue)
            parts.Add($"Range: {From:yyyy-MM-dd} → {To:yyyy-MM-dd}");
        if (!string.IsNullOrWhiteSpace(Search)) parts.Add($"Search: \"{Search}\"");
        if (!string.IsNullOrWhiteSpace(Status)) parts.Add($"Status: {Status}");
        if (CategoryId.HasValue) parts.Add($"CategoryId: {CategoryId}");
        if (CustomerId.HasValue) parts.Add($"CustomerId: {CustomerId}");
        if (SupplierId.HasValue) parts.Add($"SupplierId: {SupplierId}");
        if (IngredientId.HasValue) parts.Add($"IngredientId: {IngredientId}");
        if (!string.IsNullOrWhiteSpace(StockStatus)) parts.Add($"Stock: {StockStatus}");
        if (!string.IsNullOrWhiteSpace(Source)) parts.Add($"Source: {Source}");
        if (!string.IsNullOrWhiteSpace(Reason)) parts.Add($"Reason: {Reason}");
        return string.Join(" · ", parts);
    }
}

/// <summary>Resolved date window. End is inclusive (last tick of end day).</summary>
public class ReportRange
{
    public DateTime Start { get; set; }
    public DateTime EndExclusive { get; set; } // queries use &lt; this
    public string Label { get; set; } = string.Empty;
    public string? Error { get; set; }
}

public static class ReportPresets
{
    public const int MaxRangeDays = 1826; // ~5 years
    public const int PrintRowLimit = 5000;
    public const int ExportRowLimit = 5000;
    public static readonly int[] PageSizes = { 10, 25, 50, 100 };

    /// <summary>
    /// Week = ISO week, Monday first (same convention as the dashboard).
    /// Returns Error for end-before-start or ranges over MaxRangeDays.
    /// </summary>
    public static ReportRange Resolve(ReportFilter f, DateTime now)
    {
        var today = now.Date;
        DateTime start, endExclusive;
        string label;

        switch (f.Preset)
        {
            case "today":
                start = today; endExclusive = today.AddDays(1); label = today.ToString("MMMM d, yyyy");
                break;
            case "week":
                var dow = ((int)today.DayOfWeek + 6) % 7;
                start = today.AddDays(-dow); endExclusive = start.AddDays(7);
                label = $"Week of {start:MMM d} – {endExclusive.AddDays(-1):MMM d, yyyy}";
                break;
            case "year":
                start = new DateTime(today.Year, 1, 1);
                endExclusive = start.AddYears(1);
                label = $"Year {today.Year}";
                break;
            case "custom" when f.From.HasValue && f.To.HasValue:
                var cs = f.From.Value.Date;
                var ce = f.To.Value.Date;
                if (ce < cs)
                    return new ReportRange { Error = "End date must be on or after the start date." };
                if ((ce - cs).TotalDays > MaxRangeDays)
                    return new ReportRange { Error = $"Date range cannot exceed {MaxRangeDays / 365} years." };
                start = cs; endExclusive = ce.AddDays(1);
                label = $"{cs:MMM d, yyyy} – {ce:MMM d, yyyy}";
                break;
            case "month":
            default:
                start = new DateTime(today.Year, today.Month, 1);
                endExclusive = start.AddMonths(1);
                label = today.ToString("MMMM yyyy");
                f.Preset = "month";
                break;
        }

        return new ReportRange { Start = start, EndExclusive = endExclusive, Label = label };
    }
}
