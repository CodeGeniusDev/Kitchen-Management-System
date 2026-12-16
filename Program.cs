using KitchenManagementSystem.Data;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Hosting platforms (e.g. Railway) tell the app which port to listen on via $PORT.
var hostPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(hostPort))
    builder.WebHost.UseUrls($"http://0.0.0.0:{hostPort}");

// Behind the platform's HTTPS proxy: trust X-Forwarded-* so the app knows the
// original request was HTTPS (needed for Secure cookies and HTTPS redirection).
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});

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

    });

// Authorization: controllers opt in with [Authorize] / [Authorize(Roles=...)]
// and [AllowAnonymous] for public pages (Login, AccessDenied).
// NOTE: we deliberately do NOT use a FallbackPolicy - it would also
// challenge static files (css/js) for anonymous users and break the
// login page styling.

var app = builder.Build();

app.UseForwardedHeaders();   // must be first in the pipeline

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();   // must run BEFORE UseAuthorization

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
