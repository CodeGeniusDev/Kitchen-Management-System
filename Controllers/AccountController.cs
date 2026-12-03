using System.Security.Claims;
using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// Authentication (login/logout/access-denied) and the user's own profile.
/// </summary>
public class AccountController : Controller
{
    private readonly IAuthService _auth;
    private readonly IUserService _users;
    private readonly IWebHostEnvironment _env;

    public AccountController(IAuthService auth, IUserService users, IWebHostEnvironment env)
    {
        _auth = auth;
        _users = users;
        _env = env;
    }

    private int CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    // ---------------------------------------------------------
    // LOGIN
    // ---------------------------------------------------------
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToLocal(returnUrl);
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string emailOrUsername, string password, string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;

        var user = await _auth.ValidateCredentialsAsync(emailOrUsername, password);
        if (user == null)
        {
            // Generic message - never reveal whether email or password was wrong
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View();
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            // Absolute session cap (8h) - checked on every request
            new Claim("auth_time", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString())
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        // One session per browser: sign out any existing principal first
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8) // absolute max lifetime
            });

        return RedirectToLocal(returnUrl);
    }

    // ---------------------------------------------------------
    // LOGOUT (POST only)
    // NOTE: intentionally NOT antiforgery-validated - logout must ALWAYS
    // work even when the page holds a stale token from a previous identity.
    // A forged logout only signs the victim out (low risk, SameSite=Lax).
    // ---------------------------------------------------------
    [Authorize]
    [HttpPost]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    // ---------------------------------------------------------
    // FIRST-RUN SETUP (Development only)
    // Creates the first admin account when no active admin exists.
    // Disabled automatically once an admin is present.
    // ---------------------------------------------------------
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Setup()
    {
        if (!_env.IsDevelopment()) return NotFound();
        if (await _users.CountActiveAdminsAsync() > 0)
            return RedirectToAction(nameof(Login));
        return View(new UserFormModel { IsActive = true, Role = AppRoles.Admin });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Setup(UserFormModel model)
    {
        if (!_env.IsDevelopment()) return NotFound();
        if (await _users.CountActiveAdminsAsync() > 0)
            return RedirectToAction(nameof(Login));

        model.Role = AppRoles.Admin; // always create an Admin via setup
        if (!ModelState.IsValid) return View(model);

        var (ok, error) = await _users.CreateAsync(model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not create admin account.");
            return View(model);
        }

        TempData["Success"] = "Admin account created. Please sign in.";
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }

    // ---------------------------------------------------------
    // PROFILE (own details + change password)
    // ---------------------------------------------------------
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await _users.GetByIdAsync(CurrentUserId);
        if (user == null) return RedirectToAction(nameof(Login));

        return View(new ProfileViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Username = user.Username,
            Role = user.Role.ToString()
        });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var ok = await _users.UpdateProfileAsync(CurrentUserId, model.FullName, model.Email);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, "Could not save profile. Email may already be in use.");
            return View(model);
        }

        // Password change is optional - only when a new password was supplied
        if (!string.IsNullOrEmpty(model.NewPassword))
        {
            if (string.IsNullOrEmpty(model.CurrentPassword))
            {
                ModelState.AddModelError(string.Empty, "Current password is required to change password.");
                return View(model);
            }

            var (pwdOk, pwdError) = await _users.ChangeOwnPasswordAsync(
                CurrentUserId, model.CurrentPassword, model.NewPassword);
            if (!pwdOk)
            {
                ModelState.AddModelError(string.Empty, pwdError ?? "Could not change password.");
                return View(model);
            }
        }

        TempData["Success"] = "Profile updated successfully.";
        return RedirectToAction(nameof(Profile));
    }

    /// <summary>Only allow local return URLs (open-redirect protection).</summary>
    private IActionResult RedirectToLocal(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction("Index", "Home");
}
