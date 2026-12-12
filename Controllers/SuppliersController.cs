using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// CRUD for Suppliers. All roles can view; Admin/Manager can modify.
/// Delete is blocked while purchase records reference the supplier;
/// deactivate (IsActive=false) is the soft alternative.
/// </summary>
[Authorize]
public class SuppliersController : Controller
{
    private const int PageSize = 10;
    private readonly ISupplierService _suppliers;

    public SuppliersController(ISupplierService suppliers) => _suppliers = suppliers;

    // ---------------------------------------------------------
    // LIST: search (name/contact/phone/email) + status + sort + paging
    // ---------------------------------------------------------
    public async Task<IActionResult> Index(
        string? search, string? status, string sort = "name", int page = 1)
    {
        var (items, total) = await _suppliers.SearchAsync(search, status, sort, page, PageSize);
        var totalPages = (int)Math.Ceiling(total / (double)PageSize);
        page = Math.Clamp(page, 1, Math.Max(totalPages, 1));

        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.Sort = sort;
        ViewBag.Page = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = total;
        return View(items);
    }

    // ---------------------------------------------------------
    // DETAILS: info + purchase summary + recent purchases (read-only)
    // ---------------------------------------------------------
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var details = await _suppliers.GetDetailsAsync(id.Value);
        return details == null ? NotFound() : View(details);
    }

    // ---------------------------------------------------------
    // CREATE
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public IActionResult Create() => View("Form", new SupplierFormModel { IsActive = true });

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SupplierFormModel model)
    {
        if (!ModelState.IsValid) return View("Form", model);

        var (ok, error) = await _suppliers.CreateAsync(model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not create supplier.");
            return View("Form", model);
        }

        Flash("success", $"Supplier '{model.Name.Trim()}' created successfully.");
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
        var s = await _suppliers.GetByIdAsync(id.Value);
        if (s == null) return NotFound();

        return View("Form", new SupplierFormModel
        {
            Id = s.Id,
            Name = s.Name,
            ContactPerson = s.ContactPerson,
            Phone = s.Phone,
            Email = s.Email,
            Address = s.Address,
            IsActive = s.IsActive
        });
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, SupplierFormModel model)
    {
        if (id != model.Id) return NotFound();
        if (!ModelState.IsValid) return View("Form", model);

        var (ok, error) = await _suppliers.UpdateAsync(id, model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not update supplier.");
            return View("Form", model);
        }

        Flash("success", $"Supplier '{model.Name.Trim()}' updated successfully.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // ACTIVATE / DEACTIVATE (soft toggle; deactivated hidden from dropdowns)
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(int id, bool isActive)
    {
        var (ok, error) = await _suppliers.SetActiveAsync(id, isActive);
        Flash(ok ? "success" : "error",
             ok ? $"Supplier {(isActive ? "activated" : "deactivated")} successfully."
                : error ?? "Action failed.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    // DELETE: confirmation page -> POST; blocked while purchases exist
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var s = await _suppliers.GetByIdAsync(id.Value);
        if (s == null) return NotFound();

        ViewBag.PurchaseCount = await _suppliers.GetDetailsAsync(id.Value) is { } d
            ? d.PurchaseCount : 0;
        return View(s);
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var (ok, error, _) = await _suppliers.DeleteAsync(id);
        Flash(ok ? "success" : "error",
             ok ? "Supplier deleted successfully."
                : error ?? "Could not delete supplier.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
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
