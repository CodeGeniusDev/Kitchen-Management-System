using KitchenManagementSystem.Data;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

// Register the EF Core DbContext with the MySQL provider (Pomelo).
// The connection string is read from appsettings.json -> "ConnectionStrings" -> "DefaultConnection".
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (!string.IsNullOrEmpty(connectionString))
{
    builder.Services.AddDbContext<KitchenDbContext>(options =>
        options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));
}

// Application services (business logic lives here, not in controllers)
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IIngredientService, IngredientService>();
builder.Services.AddScoped<ISupplierService, SupplierService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.AddScoped<IRecipeService, RecipeService>();
builder.Services.AddScoped<IPurchaseService, PurchaseService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IAppSettings, AppSettingsService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<ISearchService, SearchService>();

// Cookie authentication
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = ".Kitchen.Auth";            // custom cookie name
        options.ExpireTimeSpan = TimeSpan.FromHours(8);    // sliding window
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;                    // not readable by JavaScript
        options.Cookie.SameSite = SameSiteMode.Lax;        // CSRF protection
        // Secure cookies only over HTTPS in production; plain HTTP in Development
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;

        // Live session validation on every request (DB check via 30s cache)
        options.Events = SessionValidation.Create();
    });

// Authorization: controllers opt in with [Authorize] / [Authorize(Roles=...)]
// and [AllowAnonymous] for public pages (Login, AccessDenied).
// NOTE: we deliberately do NOT use a FallbackPolicy - it would also
// challenge static files (css/js) for anonymous users and break the
// login page styling.

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Security headers + no-store on dynamic pages (prevents bfcache of private pages)
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? "";
    var isDynamic = !path.StartsWith("/css") && !path.StartsWith("/js")
                    && !path.StartsWith("/lib") && !path.StartsWith("/favicon");

    if (isDynamic)
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        context.Response.Headers["Content-Security-Policy"] =
            "default-src 'self'; " +
            "script-src 'self' 'unsafe-inline'; " +
            "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
            "font-src 'self' https://fonts.gstatic.com; " +
            "img-src 'self' data:; " +
            "connect-src 'self'; " +
            "frame-ancestors 'none'; " +
            "base-uri 'self'; " +
            "form-action 'self'";

        // Never cache dynamic pages - prevents bfcache showing stale
        // authenticated content after logout / identity switch.
        context.Response.Headers["Cache-Control"] = "no-store, no-cache";
        context.Response.Headers["Pragma"] = "no-cache";
    }

    await next();
});

// Friendly handling for stale/invalid antiforgery tokens (400 -> reload/login)
app.Use(async (context, next) =>
{
    var isHtmx = context.Request.Headers["HX-Request"].ToString() == "true";
    var isPost = HttpMethods.IsPost(context.Request.Method);

    try
    {
        await next();
    }
    catch (AntiforgeryValidationException)
    {
        // fall through to shared handling below via rethrow-free path
        await WriteAntiforgeryResponse(context, isHtmx);
        return;
    }

    // Antiforgery failures can also surface as a bare 400 without an
    // exception reaching this middleware - normalize those too.
    if (isPost && context.Response.StatusCode == StatusCodes.Status400BadRequest
        && !context.Response.HasStarted)
    {
        await WriteAntiforgeryResponse(context, isHtmx);
    }
});

static async Task WriteAntiforgeryResponse(HttpContext context, bool isHtmx)
{
    if (isHtmx)
    {
        // Tell the client to reload - the page holds a stale token
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.Headers["HX-Trigger"] =
            "{\"sessionChanged\":{\"msg\":\"Your session changed. Please reload the page.\"}}";
        context.Response.Headers["HX-Refresh"] = "true";
    }
    else
    {
        // Normal POST: friendly page with reload button (fresh token on reload)
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(
            "<!DOCTYPE html><html><head><meta charset='utf-8'><title>Session changed</title>" +
            "<style>body{font-family:system-ui;display:flex;min-height:100vh;align-items:center;justify-content:center;background:#F4F7F5}" +
            ".c{background:#fff;border:1px solid #DCE5DF;border-radius:12px;padding:32px;max-width:420px;text-align:center}" +
            "h1{font-size:18px;margin:0 0 8px}p{color:#5B6B62;margin:0 0 20px}" +
            "button{background:#1E5B3E;color:#fff;border:0;border-radius:8px;padding:10px 20px;font-size:14px;cursor:pointer}</style></head>" +
            "<body><div class='c'><h1>Your session changed</h1>" +
            "<p>The page you submitted was opened before your session changed. " +
            "Reload to get a fresh page and try again.</p>" +
            "<button onclick='location.reload()'>Reload page</button></div></body></html>");
    }
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();   // must run BEFORE UseAuthorization

// Session-expired marker set by OnValidatePrincipal -> clean 401/redirect
app.Use(async (context, next) =>
{
    if (context.Items.ContainsKey(KitchenManagementSystem.Services.SessionValidation.ExpiredKey))
    {
        var isHtmx = context.Request.Headers["HX-Request"].ToString() == "true";
        if (isHtmx)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers["HX-Redirect"] = "/Account/Login?session=expired";
        }
        else
        {
            context.Response.Redirect("/Account/Login?session=expired");
        }
        return;
    }
    await next();
});

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
