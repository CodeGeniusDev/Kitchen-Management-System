using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// Customers CRUD. All roles can view; Admin/Manager can mutate
/// (Staff view-only per phase spec default).
/// </summary>
[Authorize]
public class CustomersController : Controller
{
    private const int PageSize = 10;
    private readonly ICustomerService _customers;

    public CustomersController(ICustomerService customers) => _customers = customers;

    private bool CanManage => User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Manager);

    // ---------------------------------------------------------
    // LIST
    // ---------------------------------------------------------
    public async Task<IActionResult> Index(string? search, string sort = "name", int page = 1)
    {
        var summary = await _customers.GetSummaryAsync();
        var (items, total) = await _customers.SearchAsync(search, sort, page, PageSize);
        var totalPages = (int)Math.Ceiling(total / (double)PageSize);

        ViewBag.Search = search;
        ViewBag.Sort = sort;
        ViewBag.Page = Math.Clamp(page, 1, Math.Max(totalPages, 1));
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = total;
        ViewBag.Summary = summary;
        return View(items);
    }

    // ---------------------------------------------------------
    // DETAILS (read-only order history; order links arrive in Phase 10)
    // ---------------------------------------------------------
    public async Task<IActionResult> Details(int? id, int ordersPage = 1)
    {
        if (id == null) return NotFound();
        var details = await _customers.GetDetailsAsync(id.Value, ordersPage, 10);
        if (details == null) return NotFound();
        ViewBag.CanManage = CanManage;
        return View(details);
    }

    // ---------------------------------------------------------
    // CREATE
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public IActionResult Create() => View("Form", new CustomerFormModel());

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CustomerFormModel model)
    {
        if (!ModelState.IsValid) return View("Form", model);

        var (ok, error) = await _customers.CreateAsync(model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not create customer.");
            return View("Form", model);
        }

        Flash("success", "Customer created successfully.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // EDIT
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var customer = await _customers.GetByIdAsync(id.Value);
        if (customer == null) return NotFound();

        return View("Form", new CustomerFormModel
        {
            Id = customer.Id,
            Name = customer.Name,
            Phone = customer.Phone,
            Email = customer.Email,
            Address = customer.Address
        });
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CustomerFormModel model)
    {
        if (id != model.Id) return NotFound();
        if (!ModelState.IsValid) return View("Form", model);

        var (ok, error) = await _customers.UpdateAsync(id, model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not update customer.");
            return View("Form", model);
        }

        Flash("success", "Customer updated successfully.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // DELETE - only customers with zero orders
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var customer = await _customers.GetByIdAsync(id.Value);
        if (customer == null) return NotFound();

        var details = await _customers.GetDetailsAsync(id.Value, 1, 1);
        ViewBag.OrderCount = details?.OrderCount ?? 0;
        ViewBag.CanManage = CanManage;
        return View(customer);
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var (ok, error, _) = await _customers.DeleteAsync(id);
        Flash(ok ? "success" : "error",
             ok ? "Customer deleted successfully."
                : error ?? "Could not delete customer.");
        return RedirectToAction(nameof(Index));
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
