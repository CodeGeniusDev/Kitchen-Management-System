using System.Security.Claims;
using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// Settings area: Profile, Security (password), read-only Account info and
/// Admin-only Application settings. All writes are antiforgery-protected;
/// role/username/id can never be changed through these forms.
/// </summary>
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SettingsController : Controller
{
    private readonly IUserService _users;
    private readonly IAppSettings _appSettings;

    public SettingsController(IUserService users, IAppSettings appSettings)
    {
        _users = users;
        _appSettings = appSettings;
    }

    private int CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    // ---------------------------------------------------------
    // PROFILE (full name + email; username stays read-only)
    // ---------------------------------------------------------
    [HttpGet]
    public IActionResult Index() => RedirectToAction(nameof(Profile));

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await _users.GetByIdAsync(CurrentUserId);
        if (user == null) return RedirectToAction("Login", "Account");
        return View(ToProfileModel(user));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        var user = await _users.GetByIdAsync(CurrentUserId);
        if (user == null) return RedirectToAction("Login", "Account");

        if (!ModelState.IsValid) return View(ToProfileModel(user, model));

        // Email change requires the current password - verified with the
        // same throttling as the password-change flow.
        var emailChanged = !string.Equals(user.Email, model.Email.Trim(), StringComparison.OrdinalIgnoreCase);
        if (emailChanged)
        {
            if (string.IsNullOrEmpty(model.CurrentPassword))
            {
                ModelState.AddModelError(string.Empty, "Enter your current password to change your email.");
                return View(ToProfileModel(user, model));
            }
            var (credOk, credErr) = await _users.VerifyOwnCredentialAsync(CurrentUserId, model.CurrentPassword);
            if (!credOk)
            {
                ModelState.AddModelError(string.Empty, credErr ?? "Current password is incorrect.");
                return View(ToProfileModel(user, model));
            }
        }

        var ok = await _users.UpdateProfileAsync(CurrentUserId, model.FullName, model.Email);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, "Could not save profile. Email may already be in use.");
            return View(ToProfileModel(user, model));
        }

        Flash("success", "Profile updated successfully.");
        return RedirectToAction(nameof(Profile));
    }

    // ---------------------------------------------------------
    // SECURITY (dedicated change-password form)
    // ---------------------------------------------------------
    [HttpGet]
    public IActionResult Security() => View(new ChangePasswordFormModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Security(ChangePasswordFormModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var (ok, error) = await _users.ChangeOwnPasswordAsync(
            CurrentUserId, model.CurrentPassword, model.NewPassword);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not change password.");
            return View(model);
        }

        Flash("success", "Password changed successfully.");
        return RedirectToAction(nameof(Security));
    }

    // ---------------------------------------------------------
    // ACCOUNT (read-only information)
    // ---------------------------------------------------------
    [HttpGet]
    public async Task<IActionResult> Account()
    {
        var user = await _users.GetByIdAsync(CurrentUserId);
        if (user == null) return RedirectToAction("Login", "Account");

        return View(new AccountInfoViewModel
        {
            FullName = user.FullName,
            Username = user.Username,
            Email = user.Email,
            Role = user.Role.ToString(),
            CreatedAt = user.CreatedAt
        });
    }

    // ---------------------------------------------------------
    // APPLICATION (Admin only - enforced server-side)
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Application()
    {
        var s = await _appSettings.GetAsync();
        ViewBag.SettingsStorageUnavailable = !_appSettings.IsPersistentStorageAvailable;
        return View(new AppSettingsFormModel
        {
            BusinessName = s.BusinessName,
            CurrencySymbol = s.CurrencySymbol
        });
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Application(AppSettingsFormModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var (ok, error) = await _appSettings.SaveAsync(model.BusinessName, model.CurrencySymbol);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not save settings.");
            return View(model);
        }

        Flash("success", "Application settings saved.");
        return RedirectToAction(nameof(Application));
    }

    // ---------------------------------------------------------
    private static ProfileViewModel ToProfileModel(User user, ProfileViewModel? edits = null) =>
        new()
        {
            Id = user.Id,
            FullName = edits?.FullName ?? user.FullName,
            Email = edits?.Email ?? user.Email,
            Username = user.Username,
            Role = user.Role.ToString(),
            CurrentPassword = edits?.CurrentPassword
        };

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
