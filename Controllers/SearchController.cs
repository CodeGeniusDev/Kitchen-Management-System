using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// Global header search - GET, no-store, returns an HTML partial that the
/// top-bar search box injects client-side.
/// </summary>
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SearchController : Controller
{
    private readonly ISearchService _search;

    public SearchController(ISearchService search) => _search = search;

    [HttpGet]
    public async Task<IActionResult> Results(string? q)
    {
        var results = await _search.SearchAsync(q);
        return PartialView("_SearchResults", results);
    }
}
