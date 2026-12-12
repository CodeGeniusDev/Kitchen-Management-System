using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// Purchases CRUD + receive/cancel/delete.
/// All roles can view; Admin/Manager can mutate.
/// Receiving is atomic via IPurchaseService.ReceiveAsync (row lock + tx).
/// </summary>
[Authorize]
public class PurchasesController : Controller
{
    private const int PageSize = 10;
    private readonly IPurchaseService _purchases;

    public PurchasesController(IPurchaseService purchases) => _purchases = purchases;

    private bool CanManage => User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Manager);

    // ---------------------------------------------------------
    // LIST
    // ---------------------------------------------------------
    public async Task<IActionResult> Index(string? search, string? status, int? supplierId,
        DateTime? dateFrom, DateTime? dateTo, string sort = "newest", int page = 1)
    {
        var summary = await _purchases.GetSummaryAsync();
        var (items, total) = await _purchases.SearchAsync(
            search, status, supplierId, dateFrom, dateTo, sort, page, PageSize);
        var totalPages = (int)Math.Ceiling(total / (double)PageSize);

        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.SupplierId = supplierId;
        ViewBag.DateFrom = dateFrom?.ToString("yyyy-MM-dd");
        ViewBag.DateTo = dateTo?.ToString("yyyy-MM-dd");
        ViewBag.Sort = sort;
        ViewBag.Page = Math.Clamp(page, 1, Math.Max(totalPages, 1));
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = total;
        ViewBag.Summary = summary;
        ViewBag.Suppliers = await SupplierItems(includeInactive: true);
        return View(items);
    }

    // ---------------------------------------------------------
    // DETAILS
    // ---------------------------------------------------------
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var details = await _purchases.GetDetailsAsync(id.Value);
        if (details == null) return NotFound();
        ViewBag.CanManage = CanManage;
        return View(details);
    }

    // ---------------------------------------------------------
    // CREATE
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadLookups();
        return View("Form", new PurchaseFormModel { PurchaseDate = DateTime.Today });
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PurchaseFormModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadLookups();
            return View("Form", model);
        }

        var (ok, error, purchaseId) = await _purchases.CreateAsync(model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not create purchase.");
            await LoadLookups();
            return View("Form", model);
        }

        Flash("success", "Purchase created with status 'Ordered'.");
        return RedirectToAction(nameof(Details), new { id = purchaseId });
    }

    // ---------------------------------------------------------
    // EDIT - only while Ordered (service enforces too)
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var purchase = await _purchases.GetByIdAsync(id.Value);
        if (purchase == null) return NotFound();
        if (purchase.Status != PurchaseStatus.Ordered)
        {
            Flash("error", "Only 'Ordered' purchases can be edited.");
            return RedirectToAction(nameof(Details), new { id });
        }

        var items = await _purchases.GetItemsAsync(id.Value);
        await LoadLookups(purchase.SupplierId);

        return View("Form", new PurchaseFormModel
        {
            Id = purchase.Id,
            SupplierId = purchase.SupplierId,
            PurchaseDate = purchase.PurchaseDate,
            Notes = purchase.Notes,
            Lines = items.Select(i => new PurchaseLineInput
            {
                IngredientId = i.IngredientId,
                Quantity = i.Quantity,
                UnitCost = i.UnitCost
            }).ToList()
        });
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, PurchaseFormModel model)
    {
        if (id != model.Id) return NotFound();
        if (!ModelState.IsValid)
        {
            await LoadLookups(model.SupplierId);
            return View("Form", model);
        }

        var (ok, error) = await _purchases.UpdateAsync(id, model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not update purchase.");
            await LoadLookups(model.SupplierId);
            return View("Form", model);
        }

        Flash("success", "Purchase updated successfully.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------------------------------------------------------
    // RECEIVE - the critical atomic operation
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Receive(int id)
    {
        var (ok, error) = await _purchases.ReceiveAsync(id);
        Flash(ok ? "success" : "error",
             ok ? $"Purchase #{id} received - stock updated."
                : error ?? "Could not receive purchase.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------------------------------------------------------
    // CANCEL - only while Ordered
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var (ok, error) = await _purchases.CancelAsync(id);
        Flash(ok ? "success" : "error",
             ok ? "Purchase cancelled."
                : error ?? "Could not cancel purchase.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------------------------------------------------------
    // DELETE - only never-received purchases
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var purchase = await _purchases.GetByIdAsync(id.Value);
        if (purchase == null) return NotFound();

        ViewBag.ItemCount = (await _purchases.GetItemsAsync(id.Value)).Count;
        ViewBag.StockTxCount = await _purchases.CountStockTransactionsAsync(id.Value);
        ViewBag.CanManage = CanManage;
        return View(purchase);
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var (ok, error) = await _purchases.DeleteAsync(id);
        Flash(ok ? "success" : "error",
             ok ? "Purchase deleted successfully."
                : error ?? "Could not delete purchase.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    private async Task LoadLookups(int? selectedSupplierId = null)
    {
        var suppliers = await _purchases.GetActiveSuppliersAsync();
        ViewBag.Suppliers = suppliers.Select(s => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
        {
            Value = s.Id.ToString(),
            Text = s.Name,
            Selected = s.Id == selectedSupplierId
        }).ToList();

        var picks = await _purchases.GetIngredientPicksAsync();
        ViewBag.IngredientPicks = System.Text.Json.JsonSerializer.Serialize(
            picks.Select(p => new { id = p.Id, name = p.Name, unit = p.Unit }));
        ViewBag.CanManage = CanManage;
        ViewBag.IsEdit = selectedSupplierId.HasValue;
    }

    private async Task<List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem>> SupplierItems(bool includeInactive)
    {
        var suppliers = includeInactive
            ? await _purchases.GetAllSuppliersAsync()
            : await _purchases.GetActiveSuppliersAsync();
        return suppliers.Select(s => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
        {
            Value = s.Id.ToString(),
            Text = s.Name
        }).ToList();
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
