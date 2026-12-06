namespace KitchenManagementSystem.Services;

/// <summary>One grouped search result row.</summary>
public class SearchResultItem
{
    public required string Title { get; init; }
    public string? Subtitle { get; init; }
    public required string Href { get; init; }
}

public class SearchResultGroup
{
    public required string Label { get; init; }
    public required string Icon { get; init; }
    public List<SearchResultItem> Items { get; init; } = new();
}

public class SearchResults
{
    public string Query { get; init; } = string.Empty;
    public bool TooShort { get; set; }
    public List<SearchResultGroup> Groups { get; init; } = new();
    public int TotalShown => Groups.Sum(g => g.Items.Count);
}

/// <summary>
/// Global header search across ingredients, recipes, customers (name only),
/// suppliers, orders (by id) and purchases (by id). Every entity here is
/// viewable by every signed-in role, so no role filtering is needed -
/// results never expose fields the module pages hide (no phone/email/money).
/// </summary>
public interface ISearchService
{
    Task<SearchResults> SearchAsync(string? query);
}
