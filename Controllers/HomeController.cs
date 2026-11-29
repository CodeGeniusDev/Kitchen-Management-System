using System.Diagnostics;
using KitchenManagementSystem.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using KitchenManagementSystem.Models;

namespace KitchenManagementSystem.Controllers;

public class HomeController : Controller
{
    private readonly KitchenDbContext _db;

    public HomeController(KitchenDbContext db)
    {
        _db = db;
    }

    // Dashboard is the landing page of the application
    public IActionResult Index()
    {
        return View();
    }

    // Alias kept for future DashboardController split, or direct /Home/Dashboard URL
    public IActionResult Dashboard()
    {
        return View("Index");
    }

    /// <summary>
    /// Temporary database connectivity check (development only).
    /// Verifies: server connection, database selection, DbContext,
    /// entity-to-table mapping and basic queries.
    /// Returns NO sensitive information (no credentials, no server details).
    /// Remove or restrict this endpoint before production.
    /// </summary>
    public async Task<IActionResult> DbCheck()
    {
        try
        {
            if (!await _db.Database.CanConnectAsync())
            {
                return Content("Database: UNREACHABLE");
            }

            var users = await _db.Users.CountAsync();
            var ingredients = await _db.Ingredients.CountAsync();
            var categories = await _db.Categories.CountAsync();
            var recipes = await _db.Recipes.CountAsync();

            // Proves FK relationships load correctly (Ingredient -> Category)
            var sample = await _db.Ingredients
                .Include(i => i.Category)
                .OrderBy(i => i.Id)
                .Select(i => i.Name + " (" + i.Category!.Name + ")")
                .FirstOrDefaultAsync();

            return Content(
                "Database: OK\n" +
                $"Users: {users}, Categories: {categories}, Ingredients: {ingredients}, Recipes: {recipes}\n" +
                $"Sample mapping: {sample}");
        }
        catch (Exception)
        {
            // Never leak exception details (may contain connection info) to the client.
            return Content("Database: ERROR (check server logs)");
        }
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
