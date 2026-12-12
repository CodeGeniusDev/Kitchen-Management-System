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
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToLocal(returnUrl);
        ViewBag.ReturnUrl = returnUrl;
        return View(new LoginFormModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Login(LoginFormModel model)
    {
        ViewBag.ReturnUrl = model.ReturnUrl;
        if (!ModelState.IsValid) return View(model);

        var user = await _auth.ValidateCredentialsAsync(model.EmailOrUsername, model.Password);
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
            new Claim(ClaimTypes.Role, user.Role.ToString())
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        // Replace any existing principal in this browser.
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IsPersistent = true
            });

        return RedirectToLocal(model.ReturnUrl);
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
        Response.Headers.CacheControl = "no-store";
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
    // PROFILE - canonical page moved to /Settings/Profile.
    // Kept as a redirect so old links/bookmarks keep working.
    // ---------------------------------------------------------
    [Authorize]
    public IActionResult Profile() => RedirectToAction("Profile", "Settings");

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Profile(ProfileViewModel model) => RedirectToAction("Profile", "Settings");

    /// <summary>Only allow local return URLs (open-redirect protection).</summary>
    private IActionResult RedirectToLocal(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction("Index", "Home");
}
