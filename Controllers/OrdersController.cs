using KitchenManagementSystem.Models;
using KitchenManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KitchenManagementSystem.Controllers;

/// <summary>
/// Orders CRUD + status transitions.
/// Permission matrix (confirmed):
///   Admin/Manager - everything (create, edit Pending, all transitions, cancel, delete)
///   Staff         - view, create, forward transitions only (Pending->Preparing->Completed)
///   Anonymous     - redirect to Login
/// </summary>
[Authorize]
public class OrdersController : Controller
{
    private const int PageSize = 10;
    private readonly IOrderService _orders;

    public OrdersController(IOrderService orders) => _orders = orders;

    private bool CanManage => User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Manager);

    // ---------------------------------------------------------
    // LIST
    // ---------------------------------------------------------
    public async Task<IActionResult> Index(string? search, string? status, int? customerId,
        DateTime? dateFrom, DateTime? dateTo, string sort = "newest", int page = 1)
    {
        var summary = await _orders.GetSummaryAsync();
        var (items, total) = await _orders.SearchAsync(
            search, status, customerId, dateFrom, dateTo, sort, page, PageSize);
        var totalPages = (int)Math.Ceiling(total / (double)PageSize);

        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.CustomerId = customerId;
        ViewBag.DateFrom = dateFrom?.ToString("yyyy-MM-dd");
        ViewBag.DateTo = dateTo?.ToString("yyyy-MM-dd");
        ViewBag.Sort = sort;
        ViewBag.Page = Math.Clamp(page, 1, Math.Max(totalPages, 1));
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = total;
        ViewBag.Summary = summary;
        ViewBag.Customers = await _orders.GetCustomerOptionsAsync();
        return View(items);
    }

    // ---------------------------------------------------------
    // DETAILS
    // ---------------------------------------------------------
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var details = await _orders.GetDetailsAsync(id.Value);
        if (details == null) return NotFound();
        ViewBag.CanManage = CanManage;
        return View(details);
    }

    // ---------------------------------------------------------
    // CREATE - Admin/Manager/Staff
    // ---------------------------------------------------------
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadLookups();
        return View("Form", new OrderFormModel { OrderDate = DateTime.Now });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(OrderFormModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadLookups();
            return View("Form", model);
        }

        var (ok, error, orderId) = await _orders.CreateAsync(model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not create order.");
            await LoadLookups();
            return View("Form", model);
        }

        Flash("success", "Order created with status 'Pending'.");
        return RedirectToAction(nameof(Details), new { id = orderId });
    }

    // ---------------------------------------------------------
    // EDIT - Admin/Manager only, service enforces Pending-only
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var order = await _orders.GetByIdAsync(id.Value);
        if (order == null) return NotFound();
        if (order.Status != OrderStatus.Pending)
        {
            Flash("error", "Only 'Pending' orders can be edited.");
            return RedirectToAction(nameof(Details), new { id });
        }

        var items = await _orders.GetItemsAsync(id.Value);
        await LoadLookups(order.CustomerId);

        return View("Form", new OrderFormModel
        {
            Id = order.Id,
            CustomerId = order.CustomerId,
            OrderDate = order.OrderDate,
            Notes = order.Notes,
            Lines = items.Select(i => new OrderLineInput
            {
                RecipeId = i.RecipeId,
                Quantity = i.Quantity
            }).ToList()
        });
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, OrderFormModel model)
    {
        if (id != model.Id) return NotFound();
        if (!ModelState.IsValid)
        {
            await LoadLookups(model.CustomerId);
            return View("Form", model);
        }

        var (ok, error) = await _orders.UpdateAsync(id, model);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, error ?? "Could not update order.");
            await LoadLookups(model.CustomerId);
            return View("Form", model);
        }

        Flash("success", "Order updated successfully.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------------------------------------------------------
    // STATUS TRANSITIONS
    // forward: all roles | cancel: Admin/Manager only
    // ---------------------------------------------------------
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Transition(int id, string target)
    {
        if (!Enum.TryParse<OrderStatus>(target, true, out var t))
            return BadRequest();

        var canCancel = CanManage;
        var result = await _orders.TransitionAsync(id, t, canCancel);
        Flash(result.Ok ? "success" : "error",
             result.Ok ? $"Order #{id} is now '{t}'."
                       : result.Error ?? "Status change failed.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------------------------------------------------------
    // DELETE - Admin/Manager only, never-touched-stock orders only
    // ---------------------------------------------------------
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var order = await _orders.GetByIdAsync(id.Value);
        if (order == null) return NotFound();

        var details = await _orders.GetDetailsAsync(id.Value);
        ViewBag.StockRowCount = await _orders.CountStockRowsAsync(id.Value);
        ViewBag.CustomerName = details?.CustomerName ?? "Walk-in";
        ViewBag.CanManage = CanManage;
        return View(order);
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Manager)]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var (ok, error) = await _orders.DeleteAsync(id);
        Flash(ok ? "success" : "error",
             ok ? "Order deleted successfully."
                : error ?? "Could not delete order.");
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------
    private async Task LoadLookups(int? selectedCustomerId = null)
    {
        var customers = await _orders.GetCustomerOptionsAsync();
        ViewBag.Customers = customers.Select(c => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
        {
            Value = c.Id.ToString(),
            Text = c.Name + (c.Phone != null ? $" ({c.Phone})" : ""),
            Selected = c.Id == selectedCustomerId
        }).ToList();

        var stockData = await _orders.GetFormStockDataAsync();
        ViewBag.RecipePicks = System.Text.Json.JsonSerializer.Serialize(
            stockData.Recipes.Select(r => new { id = r.Id, name = r.Name, price = r.SellingPrice }));
        ViewBag.StockData = System.Text.Json.JsonSerializer.Serialize(new
        {
            recipeIngredients = stockData.RecipeIngredients.ToDictionary(
                kv => kv.Key.ToString(),
                kv => kv.Value.Select(i => new { id = i.IngredientId, name = i.Name, unit = i.Unit, qty = i.Quantity })),
            stock = stockData.Stock
        });
        ViewBag.CanManage = CanManage;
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
