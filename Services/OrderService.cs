using System.Data;
using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Orders CRUD + state machine + stock deduction/restore.
///
/// STATE MACHINE:
///   Pending --(deduct stock)--> Preparing --> Completed
///      \                            /
///       \--(no stock)--&gt; Cancelled &lt;--(restore stock)--/
///   Completed and Cancelled are terminal.
///
/// EXACTLY-ONCE GUARANTEES (no schema columns - derived from the ledger):
///   - Deduction happens only on Pending->Preparing, inside ONE tx that
///     locks the order row (SELECT ... FOR UPDATE) and re-checks status.
///     Before deducting it verifies NO Sale rows exist with
///     Reference="ORD-{id}". The row lock serializes every transition, so
///     concurrent/double requests can deduct at most once; forward moves
///     never re-deduct.
///   - Cancel from Preparing restores each deducted qty as an Adjustment
///     (+qty) with Reference="ORD-{id}:REV", guarded by checking that no
///     REV rows exist yet - restore happens at most once.
///   - Cancel from Pending touches only the status (nothing was deducted).
///
/// PRICES: OrderItems.UnitPrice snapshots the recipe's SellingPrice on the
/// server at write time. Client prices/totals are never trusted.
/// </summary>
public class OrderService : IOrderService
{
    private readonly KitchenDbContext _db;
    private readonly IInventoryService _inventory;
    private readonly ICustomerService _customers;

    public OrderService(KitchenDbContext db, IInventoryService inventory, ICustomerService customers)
    {
        _db = db;
        _inventory = inventory;
        _customers = customers;
    }

    private static string DeductRef(int id) => $"ORD-{id}";
    private static string RestoreRef(int id) => $"ORD-{id}:REV";

    // ---------------------------------------------------------
    // READS
    // ---------------------------------------------------------

    public async Task<OrderSummary> GetSummaryAsync()
    {
        var rows = await _db.Orders
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Pending = g.Count(o => o.Status == OrderStatus.Pending),
                Preparing = g.Count(o => o.Status == OrderStatus.Preparing),
                Completed = g.Count(o => o.Status == OrderStatus.Completed),
                // Revenue = Completed ONLY (OrderMetrics); pipeline shown separately.
                Revenue = g.Where(o => o.Status == OrderStatus.Completed)
                           .Sum(o => (decimal?)o.TotalAmount) ?? 0m,
                PipelineValue = g.Where(o => o.Status == OrderStatus.Pending || o.Status == OrderStatus.Preparing)
                           .Sum(o => (decimal?)o.TotalAmount) ?? 0m
            }).FirstOrDefaultAsync();

        return new OrderSummary
        {
            TotalOrders = rows?.Total ?? 0,
            PendingCount = rows?.Pending ?? 0,
            PreparingCount = rows?.Preparing ?? 0,
            CompletedCount = rows?.Completed ?? 0,
            Revenue = rows?.Revenue ?? 0m,
            InPipelineValue = rows?.PipelineValue ?? 0m
        };
    }

    public async Task<(List<OrderListItem> Items, int TotalCount)> SearchAsync(
        string? search, string? status, int? customerId,
        DateTime? dateFrom, DateTime? dateTo, string sort, int page, int pageSize)
    {
        var query =
            from o in _db.Orders
            join c in _db.Customers on o.CustomerId equals (int?)c.Id into cj
            from c in cj.DefaultIfEmpty()
            select new
            {
                O = o,
                CustomerName = c != null ? c.Name : "Walk-in",
                Cnt = o.OrderItems.Count
            };

        if (!string.IsNullOrWhiteSpace(search))
        {
            if (int.TryParse(search, out var oid))
                query = query.Where(x => x.O.Id == oid
                    || x.CustomerName.Contains(search)
                    || (x.O.Notes != null && x.O.Notes.Contains(search)));
            else
                query = query.Where(x => x.CustomerName.Contains(search)
                    || (x.O.Notes != null && x.O.Notes.Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(status)
            && Enum.TryParse<OrderStatus>(status, true, out var st))
            query = query.Where(x => x.O.Status == st);

        if (customerId is > 0)
            query = query.Where(x => x.O.CustomerId == customerId.Value);
        else if (customerId == -1) // walk-in filter
            query = query.Where(x => x.O.CustomerId == null);

        if (dateFrom.HasValue)
            query = query.Where(x => x.O.OrderDate >= dateFrom.Value.Date);
        if (dateTo.HasValue)
            query = query.Where(x => x.O.OrderDate < dateTo.Value.Date.AddDays(1));

        query = sort switch
        {
            "oldest" => query.OrderBy(x => x.O.OrderDate).ThenBy(x => x.O.Id),
            "total" => query.OrderBy(x => x.O.TotalAmount),
            "total_desc" => query.OrderByDescending(x => x.O.TotalAmount),
            "customer" => query.OrderBy(x => x.CustomerName),
            _ => query.OrderByDescending(x => x.O.OrderDate).ThenByDescending(x => x.O.Id)
        };

        var total = await query.CountAsync();
        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        var items = rows.Select(x => new OrderListItem
        {
            Id = x.O.Id,
            CustomerName = x.CustomerName,
            CustomerId = x.O.CustomerId,
            OrderDate = x.O.OrderDate,
            ItemCount = x.Cnt,
            TotalAmount = x.O.TotalAmount,
            Status = x.O.Status,
            Notes = x.O.Notes
        }).ToList();

        return (items, total);
    }

    public async Task<OrderDetails?> GetDetailsAsync(int id)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return null;

        var customerName = order.CustomerId == null ? "Walk-in"
            : await _db.Customers.Where(c => c.Id == order.CustomerId)
                .Select(c => c.Name).FirstOrDefaultAsync() ?? "Walk-in";

        var deductRef = DeductRef(id);
        var restoreRef = RestoreRef(id);

        var stockTx = await (
            from t in _db.StockTransactions
            join i in _db.Ingredients on t.IngredientId equals i.Id
            where t.Reference == deductRef || t.Reference == restoreRef
            orderby t.CreatedAt
            select new StockTransactionItem
            {
                Id = t.Id,
                IngredientId = t.IngredientId,
                IngredientName = i.Name,
                TransactionType = t.TransactionType,
                Quantity = t.Quantity,
                Reference = t.Reference,
                Notes = t.Notes,
                CreatedAt = t.CreatedAt
            }).ToListAsync();

        return new OrderDetails
        {
            Order = order,
            CustomerName = customerName,
            CustomerId = order.CustomerId,
            Items = await GetItemsAsync(id),
            Requirements = await GetRequirementsAsync(id),
            StockTransactions = stockTx,
            StockDeducted = stockTx.Any(t => t.Reference == deductRef),
            StockRestored = stockTx.Any(t => t.Reference == restoreRef)
        };
    }

    public Task<Order?> GetByIdAsync(int id) =>
        _db.Orders.FirstOrDefaultAsync(o => o.Id == id);

    public async Task<List<OrderLineItem>> GetItemsAsync(int orderId)
    {
        return await (
            from oi in _db.OrderItems
            join r in _db.Recipes on oi.RecipeId equals r.Id
            where oi.OrderId == orderId
            orderby r.Name
            select new OrderLineItem
            {
                RecipeId = r.Id,
                RecipeName = r.Name,
                Quantity = oi.Quantity,
                UnitPrice = oi.UnitPrice
            }).ToListAsync();
    }

    /// <summary>
    /// required[ing] = SUM over items of (recipeIngredient.Qty * item.Qty).
    /// Available = current SUM(Inventories). One grouped query.
    /// </summary>
    public async Task<List<StockRequirement>> GetRequirementsForLinesAsync(
        List<(int RecipeId, int Quantity)> lines)
    {
        if (lines.Count == 0) return new List<StockRequirement>();

        var recipeIds = lines.Select(l => l.RecipeId).Distinct().ToList();
        var recipeQty = lines.GroupBy(l => l.RecipeId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

        // Materialize recipe->ingredient lines (small data), then aggregate
        // required = SUM(line.Qty * orderQty[recipe]) per ingredient in memory.
        var ings = await (
            from ri in _db.RecipeIngredients
            join i in _db.Ingredients on ri.IngredientId equals i.Id
            where recipeIds.Contains(ri.RecipeId)
            select new { ri.RecipeId, ri.IngredientId, i.Name, i.Unit, ri.Quantity })
            .ToListAsync();

        var reqs = ings
            .GroupBy(x => new { x.IngredientId, x.Name, x.Unit })
            .Select(g => new
            {
                g.Key.IngredientId,
                g.Key.Name,
                g.Key.Unit,
                Required = g.Sum(x => x.Quantity * recipeQty[x.RecipeId])
            }).ToList();

        var ids = reqs.Select(r => r.IngredientId).ToList();
        var stocks = await _db.Inventories
            .Where(v => ids.Contains(v.IngredientId))
            .GroupBy(v => v.IngredientId)
            .Select(g => new { Id = g.Key, Qty = g.Sum(v => v.QuantityInStock) })
            .ToListAsync();
        var stockMap = stocks.ToDictionary(s => s.Id, s => s.Qty);

        return reqs.Select(r => new StockRequirement
        {
            IngredientId = r.IngredientId,
            IngredientName = r.Name,
            Unit = r.Unit,
            Required = r.Required,
            Available = stockMap.GetValueOrDefault(r.IngredientId)
        }).OrderBy(r => r.IngredientName).ToList();
    }

    public async Task<List<StockRequirement>> GetRequirementsAsync(int orderId)
    {
        var rows = await _db.OrderItems
            .Where(oi => oi.OrderId == orderId)
            .Select(oi => new { oi.RecipeId, oi.Quantity })
            .ToListAsync();
        return await GetRequirementsForLinesAsync(
            rows.Select(r => (r.RecipeId, r.Quantity)).ToList());
    }

    public async Task<List<OrderRecipeOption>> GetActiveRecipesAsync() =>
        await _db.Recipes.Where(r => r.IsActive).OrderBy(r => r.Name)
            .Select(r => new OrderRecipeOption { Id = r.Id, Name = r.Name, SellingPrice = r.SellingPrice })
            .ToListAsync();

    public async Task<OrderFormStockData> GetFormStockDataAsync()
    {
        var recipes = await GetActiveRecipesAsync();
        var recipeIds = recipes.Select(r => r.Id).ToList();

        var ings = await (
            from ri in _db.RecipeIngredients
            join i in _db.Ingredients on ri.IngredientId equals i.Id
            where recipeIds.Contains(ri.RecipeId)
            select new { ri.RecipeId, ri.IngredientId, i.Name, i.Unit, ri.Quantity })
            .ToListAsync();

        var recipeIngredients = ings
            .GroupBy(x => x.RecipeId)
            .ToDictionary(g => g.Key,
                g => g.Select(x => new RecipeIngredientRef
                {
                    IngredientId = x.IngredientId,
                    Name = x.Name,
                    Unit = x.Unit,
                    Quantity = x.Quantity
                }).ToList());

        var ingIds = ings.Select(x => x.IngredientId).Distinct().ToList();
        var stock = await _db.Inventories
            .Where(v => ingIds.Contains(v.IngredientId))
            .GroupBy(v => v.IngredientId)
            .Select(g => new { Id = g.Key, Qty = g.Sum(v => v.QuantityInStock) })
            .ToListAsync();

        return new OrderFormStockData
        {
            Recipes = recipes,
            RecipeIngredients = recipeIngredients,
            Stock = stock.ToDictionary(s => s.Id, s => s.Qty)
        };
    }

    public Task<List<CustomerOption>> GetCustomerOptionsAsync() =>
        _customers.GetActiveCustomersAsync();

    public Task<int> CountStockRowsAsync(int orderId)
    {
        var d = DeductRef(orderId);
        var r = RestoreRef(orderId);
        return _db.StockTransactions
            .CountAsync(t => t.Reference == d || t.Reference == r);
    }

    // ---------------------------------------------------------
    // WRITES
    // ---------------------------------------------------------

    public async Task<(bool Ok, string? Error, int? OrderId)> CreateAsync(OrderFormModel model)
    {
        var validation = await ValidateAsync(model);
        if (validation != null) return (false, validation, null);

        var recipeInfo = await GetRecipePricesAsync(ValidLines(model));

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var order = new Order
            {
                CustomerId = model.CustomerId is > 0 ? model.CustomerId : null,
                OrderDate = model.OrderDate,
                Notes = model.Notes,
                Status = OrderStatus.Pending,
                TotalAmount = ValidLines(model).Sum(l =>
                    l.Quantity * recipeInfo[l.RecipeId].SellingPrice)
            };
            _db.Orders.Add(order);
            await _db.SaveChangesAsync();

            foreach (var line in ValidLines(model))
            {
                _db.OrderItems.Add(new OrderItem
                {
                    OrderId = order.Id,
                    RecipeId = line.RecipeId,
                    Quantity = line.Quantity,
                    UnitPrice = recipeInfo[line.RecipeId].SellingPrice // server snapshot
                });
            }
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return (true, null, order.Id);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync();
            return (false, "Could not save the order. Please try again.", null);
        }
    }

    /// <summary>Edit only while Pending. Price rule: lines whose recipe was
    /// already on the order KEEP their stored UnitPrice snapshot; genuinely
    /// new recipes get the current SellingPrice.</summary>
    public async Task<(bool Ok, string? Error)> UpdateAsync(int id, OrderFormModel model)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return (false, "Order not found.");
        if (order.Status != OrderStatus.Pending)
            return (false, "Only orders with status 'Pending' can be edited.");

        var validation = await ValidateAsync(model);
        if (validation != null) return (false, validation);

        var oldPrices = await _db.OrderItems
            .Where(oi => oi.OrderId == id)
            .ToDictionaryAsync(oi => oi.RecipeId, oi => oi.UnitPrice);
        var newRecipes = await GetRecipePricesAsync(ValidLines(model));

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            order.CustomerId = model.CustomerId is > 0 ? model.CustomerId : null;
            order.OrderDate = model.OrderDate;
            order.Notes = model.Notes;
            order.TotalAmount = ValidLines(model).Sum(l =>
                l.Quantity * PriceFor(l.RecipeId, oldPrices, newRecipes));

            var oldItems = await _db.OrderItems.Where(oi => oi.OrderId == id).ToListAsync();
            _db.OrderItems.RemoveRange(oldItems);
            await _db.SaveChangesAsync();

            foreach (var line in ValidLines(model))
            {
                _db.OrderItems.Add(new OrderItem
                {
                    OrderId = id,
                    RecipeId = line.RecipeId,
                    Quantity = line.Quantity,
                    UnitPrice = PriceFor(line.RecipeId, oldPrices, newRecipes)
                });
            }
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return (true, null);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync();
            return (false, "Could not update the order. Please try again.");
        }
    }

    /// <summary>
    /// The state machine. canCancel separates permission (Staff cannot cancel)
    /// from transition validity. Everything inside one locked transaction.
    /// </summary>
    public async Task<OrderTransitionResult> TransitionAsync(int id, OrderStatus target, bool canCancel)
    {
        var conn = _db.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync();

        await using var tx = await _db.Database.BeginTransactionAsync();
        var dbTx = tx.GetDbTransaction();

        try
        {
            // 1) Lock the order row - serializes ALL transitions.
            OrderStatus current;
            await using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = dbTx;
                cmd.CommandText = "SELECT Status FROM Orders WHERE Id = @id FOR UPDATE";
                var p = cmd.CreateParameter();
                p.ParameterName = "@id";
                p.Value = id;
                cmd.Parameters.Add(p);
                await using var reader = await cmd.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                {
                    await tx.RollbackAsync();
                    return new OrderTransitionResult(false, "Order not found.");
                }
                current = Enum.Parse<OrderStatus>(reader.GetString(0));
            }

            // 2) Validate the transition.
            var isCancel = target == OrderStatus.Cancelled;
            var valid = (current, target) switch
            {
                (OrderStatus.Pending, OrderStatus.Preparing) => true,
                (OrderStatus.Preparing, OrderStatus.Completed) => true,
                (OrderStatus.Pending, OrderStatus.Cancelled) => true,
                (OrderStatus.Preparing, OrderStatus.Cancelled) => true,
                _ => false
            };
            if (!valid)
            {
                await tx.RollbackAsync();
                return new OrderTransitionResult(false,
                    $"Cannot move an order from '{current}' to '{target}'.");
            }
            if (isCancel && !canCancel)
            {
                await tx.RollbackAsync();
                return new OrderTransitionResult(false, "You do not have permission to cancel orders.");
            }

            var deductRef = DeductRef(id);
            var restoreRef = RestoreRef(id);

            // 3) Stock work.
            if (current == OrderStatus.Pending && target == OrderStatus.Preparing)
            {
                // Exactly-once: skip if deduction rows already exist.
                var alreadyDeducted = await _db.StockTransactions
                    .AnyAsync(t => t.Reference == deductRef);
                if (!alreadyDeducted)
                {
                    var requirements = await GetRequirementsAsync(id);
                    var shorts = requirements.Where(r => r.IsShort).ToList();
                    if (shorts.Count > 0)
                    {
                        await tx.RollbackAsync();
                        var detail = string.Join("; ", shorts.Select(s =>
                            $"{s.IngredientName}: need {s.Required:N2} {s.Unit}, have {s.Available:N2}"));
                        return new OrderTransitionResult(false,
                            $"Insufficient stock - {detail}.");
                    }

                    foreach (var req in requirements)
                    {
                        var result = await _inventory.StockMovementInTransactionAsync(
                            req.IngredientId, TransactionType.Sale, req.Required,
                            deductRef, $"Order #{id} prepared", tx);
                        if (!result.Ok)
                        {
                            await tx.RollbackAsync();
                            return new OrderTransitionResult(false,
                                result.Error ?? "Could not deduct stock.");
                        }
                    }
                }
            }
            else if (isCancel && current == OrderStatus.Preparing)
            {
                // Restore exactly once, only if a deduction exists and no
                // restore rows exist yet.
                var alreadyRestored = await _db.StockTransactions
                    .AnyAsync(t => t.Reference == restoreRef);
                var wasDeducted = await _db.StockTransactions
                    .AnyAsync(t => t.Reference == deductRef);

                if (wasDeducted && !alreadyRestored)
                {
                    // Reconstruct what was deducted: group Sale rows by
                    // ingredient for this order's reference.
                    var deducted = await _db.StockTransactions
                        .Where(t => t.Reference == deductRef)
                        .GroupBy(t => t.IngredientId)
                        .Select(g => new { Id = g.Key, Qty = g.Sum(t => t.Quantity) })
                        .ToListAsync();

                    foreach (var d in deducted)
                    {
                        var result = await _inventory.StockMovementInTransactionAsync(
                            d.Id, TransactionType.Adjustment, d.Qty,
                            restoreRef, $"Order #{id} cancelled - stock restored", tx);
                        if (!result.Ok)
                        {
                            await tx.RollbackAsync();
                            return new OrderTransitionResult(false,
                                result.Error ?? "Could not restore stock.");
                        }
                    }
                }
            }

            // 4) Change status + commit - all or nothing.
            var order = await _db.Orders.FirstAsync(o => o.Id == id);
            order.Status = target;
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return new OrderTransitionResult(true);
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    /// <summary>Delete only orders that never produced ANY stock ledger rows
    /// (Pending, or Cancelled-before-deduction). Lines + order in one tx.</summary>
    public async Task<(bool Ok, string? Error)> DeleteAsync(int id)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return (false, "Order not found.");
        if (order.Status != OrderStatus.Pending && order.Status != OrderStatus.Cancelled)
            return (false, "Only 'Pending' or 'Cancelled' orders can be deleted.");

        var stockRows = await CountStockRowsAsync(id);
        if (stockRows > 0)
            return (false,
                "Cannot delete: this order has stock transactions (deducted or restored stock).");

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var items = await _db.OrderItems.Where(oi => oi.OrderId == id).ToListAsync();
            _db.OrderItems.RemoveRange(items);
            _db.Orders.Remove(order);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return (true, null);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync();
            return (false, "Could not delete the order. Please try again.");
        }
    }

    // ---------------------------------------------------------
    // Validation helpers
    // ---------------------------------------------------------

    private static List<OrderLineInput> ValidLines(OrderFormModel model) =>
        model.Lines.Where(l => l.RecipeId > 0 && l.Quantity > 0).ToList();

    private async Task<string?> ValidateAsync(OrderFormModel model)
    {
        var lines = ValidLines(model);
        if (lines.Count == 0)
            return "An order needs at least one item.";
        if (lines.Any(l => l.Quantity <= 0 || l.Quantity > 1000))
            return "Every item quantity must be between 1 and 1000.";
        if (lines.Select(l => l.RecipeId).Distinct().Count() != lines.Count)
            return "The same recipe cannot appear twice in one order.";

        if (model.CustomerId is > 0)
        {
            var exists = await _db.Customers.AnyAsync(c => c.Id == model.CustomerId.Value);
            if (!exists) return "Please select a valid customer.";
        }

        var ids = lines.Select(l => l.RecipeId).ToList();
        var recipes = await _db.Recipes
            .Where(r => ids.Contains(r.Id))
            .Select(r => new { r.Id, r.IsActive })
            .ToListAsync();

        if (recipes.Count != ids.Distinct().Count())
            return "One or more selected recipes no longer exist.";
        if (recipes.Any(r => !r.IsActive))
            return "One or more selected recipes are inactive.";

        return null;
    }

    private async Task<Dictionary<int, (string Name, decimal SellingPrice)>> GetRecipePricesAsync(
        List<OrderLineInput> lines)
    {
        var ids = lines.Select(l => l.RecipeId).Distinct().ToList();
        return await _db.Recipes
            .Where(r => ids.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, r => (r.Name, r.SellingPrice));
    }

    private static decimal PriceFor(int recipeId,
        Dictionary<int, decimal> oldPrices,
        Dictionary<int, (string Name, decimal SellingPrice)> newRecipes) =>
        oldPrices.TryGetValue(recipeId, out var p) ? p : newRecipes[recipeId].SellingPrice;
}
