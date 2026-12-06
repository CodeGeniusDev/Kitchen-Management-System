using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.Controllers;

/// <summary>Static, role-aware Help Center. No external resources - works offline.</summary>
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class HelpController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        ViewBag.IsManager = User.IsInRole("Admin") || User.IsInRole("Manager");
        ViewBag.IsAdmin = User.IsInRole("Admin");
        return View();
    }
}
