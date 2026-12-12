using System.Security.Claims;
using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// Admin-only user management: list, create, edit, activate/deactivate.
/// No hard delete - deactivated users simply cannot log in.
/// </summary>
[Authorize(Roles = AppRoles.Admin)]
public class UsersController : Controller
{
    private const int PageSize = 10;
    private readonly IUserService _users;

    public UsersController(IUserService users) => _users = users;

    private int CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    // ---------------------------------------------------------
    // LIST: search + role filter + pagination
    // ---------------------------------------------------------
    public async Task<IActionResult> Index(string? search, string? role, int page = 1)
    {
        var (items, total) = await _users.SearchAsync(search, role, page, PageSize);
        var totalPages = (int)Math.Ceiling(total / (double)PageSize);

        ViewBag.Search = search;
        ViewBag.Role = role;
        ViewBag.Page = Math.Clamp(page, 1, Math.Max(totalPages, 1));
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = total;
        ViewBag.CurrentUserId = CurrentUserId;
        ViewBag.Roles = new List<SelectListItem>
        {
            new() { Value = "", Text = "All Roles" },
            new() { Value = AppRoles.Admin, Text = AppRoles.Admin },
            new() { Value = AppRoles.Manager, Text = AppRoles.Manager },
            new() { Value = AppRoles.Staff, Text = AppRoles.Staff }
        };
        return View(items);
    }

    // ---------------------------------------------------------
    // CREATE
    // ---------------------------------------------------------
    [HttpGet]
    public IActionResult Create()
    {
        LoadRoleDropdown();
        return View(new UserFormModel { IsActive = true, Role = AppRoles.Staff });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserFormModel model)
    {
        if (!ModelState.IsValid)
        {
            LoadRoleDropdown(model.Role);
            return View(model);
        }

        var (ok, error) = await _users.CreateAsync(model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not create user.");
            LoadRoleDropdown(model.Role);
            return View(model);
        }

        Flash("success", $"User '{model.FullName}' created successfully.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // EDIT
    // ---------------------------------------------------------
    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var user = await _users.GetByIdAsync(id.Value);
        if (user == null) return NotFound();

        LoadRoleDropdown(user.Role.ToString());
        return View(new UserFormModel
        {
            Id = user.Id,
            FullName = user.FullName,
            Username = user.Username,
            Email = user.Email,
            Role = user.Role.ToString(),
            IsActive = user.IsActive
            // Password left blank = keep current
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, UserFormModel model)
    {
        if (id != model.Id) return NotFound();
        if (!ModelState.IsValid)
        {
            LoadRoleDropdown(model.Role);
            return View(model);
        }

        var (ok, error) = await _users.UpdateAsync(id, model, CurrentUserId);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not update user.");
            LoadRoleDropdown(model.Role);
            return View(model);
        }

        Flash("success", $"User '{model.FullName}' updated successfully.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // ACTIVATE / DEACTIVATE (POST, antiforgery; no hard delete)
    // ---------------------------------------------------------
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(int id, bool isActive)
    {
        var (ok, error) = await _users.SetActiveAsync(id, isActive, CurrentUserId);
        Flash(ok ? "success" : "error",
             ok ? $"User {(isActive ? "activated" : "deactivated")} successfully."
                : error ?? "Action failed.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------
    private void LoadRoleDropdown(string? selected = null)
    {
        ViewBag.Roles = new List<SelectListItem>
        {
            new() { Value = AppRoles.Admin, Text = "Admin", Selected = selected == AppRoles.Admin },
            new() { Value = AppRoles.Manager, Text = "Manager", Selected = selected == AppRoles.Manager },
            new() { Value = AppRoles.Staff, Text = "Staff", Selected = selected == AppRoles.Staff }
        };
    }

    private void Flash(string type, string message)
    {
        var isHtmx = Request.Headers["HX-Request"].ToString() == "true";
        if (isHtmx)
        {
            var payload = System.Text.Json.JsonSerializer.Serialize(
                new { showToast = new { type, msg = message } });
            Response.Headers["HX-Trigger"] = payload;
        }
        else
        {
            TempData[type == "success" ? "Success" : "Error"] = message;
        }
    }
}
