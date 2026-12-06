using System.Data;
using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Purchase CRUD + atomic receiving.
///
/// RECEIVE (exactly-once): one DB transaction -> SELECT ... FOR UPDATE on the
/// purchase row -> re-check Status == Ordered -> stock-in every item through
/// IInventoryService.StockInInTransactionAsync (Reference = "PO-{id}", type
/// Purchase) -> set Status = Received -> commit. Any failure rolls back
/// everything; the row lock serializes concurrent receives so stock can only
/// ever be added once.
///
/// Totals are ALWAYS computed server-side from line qty*unitCost - client
/// totals are never trusted. No schema changes needed.
/// </summary>
public class PurchaseService : IPurchaseService
{
    private readonly KitchenDbContext _db;
    private readonly IInventoryService _inventory;

    public PurchaseService(KitchenDbContext db, IInventoryService inventory)
    {
        _db = db;
        _inventory = inventory;
    }

    // ---------------------------------------------------------
    // READS
    // ---------------------------------------------------------

    public async Task<PurchaseSummary> GetSummaryAsync()
    {
        var rows = await _db.Purchases
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Ordered = g.Count(p => p.Status == PurchaseStatus.Ordered),
                Received = g.Count(p => p.Status == PurchaseStatus.Received),
                Cancelled = g.Count(p => p.Status == PurchaseStatus.Cancelled),
                Spent = g.Where(p => p.Status == PurchaseStatus.Received)
                         .Sum(p => (decimal?)p.TotalAmount) ?? 0m
            }).FirstOrDefaultAsync();

        return new PurchaseSummary
        {
            TotalPurchases = rows?.Total ?? 0,
            OrderedCount = rows?.Ordered ?? 0,
            ReceivedCount = rows?.Received ?? 0,
            CancelledCount = rows?.Cancelled ?? 0,
            TotalSpent = rows?.Spent ?? 0m
        };
    }

    public async Task<(List<PurchaseListItem> Items, int TotalCount)> SearchAsync(
        string? search, string? status, int? supplierId,
        DateTime? dateFrom, DateTime? dateTo, string sort, int page, int pageSize)
    {
        var query =
            from p in _db.Purchases
            join s in _db.Suppliers on p.SupplierId equals s.Id
            select new { P = p, S = s.Name, Cnt = p.PurchaseItems.Count };

        if (!string.IsNullOrWhiteSpace(search))
        {
            if (int.TryParse(search, out var pid))
                query = query.Where(x => x.P.Id == pid
                    || x.S.Contains(search)
                    || (x.P.Notes != null && x.P.Notes.Contains(search)));
            else
                query = query.Where(x => x.S.Contains(search)
                    || (x.P.Notes != null && x.P.Notes.Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(status)
            && Enum.TryParse<PurchaseStatus>(status, true, out var st))
            query = query.Where(x => x.P.Status == st);

        if (supplierId is > 0)
            query = query.Where(x => x.P.SupplierId == supplierId.Value);

        if (dateFrom.HasValue)
            query = query.Where(x => x.P.PurchaseDate >= dateFrom.Value.Date);
        if (dateTo.HasValue)
            query = query.Where(x => x.P.PurchaseDate < dateTo.Value.Date.AddDays(1));

        query = sort switch
        {
            "oldest" => query.OrderBy(x => x.P.PurchaseDate).ThenBy(x => x.P.Id),
            "total" => query.OrderBy(x => x.P.TotalAmount),
            "total_desc" => query.OrderByDescending(x => x.P.TotalAmount),
            "supplier" => query.OrderBy(x => x.S),
            _ => query.OrderByDescending(x => x.P.PurchaseDate).ThenByDescending(x => x.P.Id)
        };

        var total = await query.CountAsync();
        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        var items = rows.Select(x => new PurchaseListItem
        {
            Id = x.P.Id,
            SupplierName = x.S,
            PurchaseDate = x.P.PurchaseDate,
            ItemCount = x.Cnt,
            TotalAmount = x.P.TotalAmount,
            Status = x.P.Status,
            Notes = x.P.Notes
        }).ToList();

        return (items, total);
    }

    public async Task<PurchaseDetails?> GetDetailsAsync(int id)
    {
        var purchase = await _db.Purchases
            .Include(p => p.Supplier)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (purchase == null) return null;

        var details = new PurchaseDetails
        {
            Purchase = purchase,
            SupplierName = purchase.Supplier?.Name ?? "—"
        };
        details.Items = await GetItemsAsync(id);

        // Stock transactions created by receiving this purchase (Reference = "PO-{id}").
        var reference = $"PO-{id}";
        details.StockTransactions = await (
            from t in _db.StockTransactions
            join i in _db.Ingredients on t.IngredientId equals i.Id
            where t.Reference == reference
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

        return details;
    }

    public Task<Purchase?> GetByIdAsync(int id) =>
        _db.Purchases.Include(p => p.Supplier).FirstOrDefaultAsync(p => p.Id == id);

    public async Task<List<PurchaseLineItem>> GetItemsAsync(int purchaseId)
    {
        return await (
            from pi in _db.PurchaseItems
            join i in _db.Ingredients on pi.IngredientId equals i.Id
            where pi.PurchaseId == purchaseId
            orderby i.Name
            select new PurchaseLineItem
            {
                IngredientId = i.Id,
                IngredientName = i.Name,
                Unit = i.Unit,
                Quantity = pi.Quantity,
                UnitCost = pi.UnitCost
            }).ToListAsync();
    }

    public async Task<List<SupplierOption>> GetActiveSuppliersAsync() =>
        await _db.Suppliers.Where(s => s.IsActive).OrderBy(s => s.Name)
            .Select(s => new SupplierOption { Id = s.Id, Name = s.Name })
            .ToListAsync();

    public async Task<List<SupplierOption>> GetAllSuppliersAsync() =>
        await _db.Suppliers.OrderBy(s => s.Name)
            .Select(s => new SupplierOption { Id = s.Id, Name = s.Name })
            .ToListAsync();

    public async Task<List<PurchaseIngredientPick>> GetIngredientPicksAsync() =>
        await _db.Ingredients.Where(i => i.IsActive).OrderBy(i => i.Name)
            .Select(i => new PurchaseIngredientPick
            {
                Id = i.Id,
                Name = i.Name,
                Unit = i.Unit
            }).ToListAsync();

    public Task<int> CountStockTransactionsAsync(int purchaseId) =>
        _db.StockTransactions.CountAsync(t => t.Reference == $"PO-{purchaseId}");

    // ---------------------------------------------------------
    // WRITES - all multi-row writes inside ONE transaction
    // ---------------------------------------------------------

    public async Task<(bool Ok, string? Error, int? PurchaseId)> CreateAsync(PurchaseFormModel model)
    {
        var validation = await ValidateAsync(model);
        if (validation != null) return (false, validation, null);

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var purchase = new Purchase
            {
                SupplierId = model.SupplierId,
                PurchaseDate = model.PurchaseDate,
                Notes = model.Notes,
                Status = PurchaseStatus.Ordered, // new purchases always start Ordered
                TotalAmount = model.Lines.Sum(l => l.Quantity * l.UnitCost)
            };
            _db.Purchases.Add(purchase);
            await _db.SaveChangesAsync();

            foreach (var line in DedupLines(model.Lines))
            {
                _db.PurchaseItems.Add(new PurchaseItem
                {
                    PurchaseId = purchase.Id,
                    IngredientId = line.IngredientId,
                    Quantity = line.Quantity,
                    UnitCost = line.UnitCost
                });
            }
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return (true, null, purchase.Id);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync();
            return (false, "Could not save the purchase. Please try again.", null);
        }
    }

    /// <summary>Only while Ordered.</summary>
    public async Task<(bool Ok, string? Error)> UpdateAsync(int id, PurchaseFormModel model)
    {
        var purchase = await _db.Purchases.FirstOrDefaultAsync(p => p.Id == id);
        if (purchase == null) return (false, "Purchase not found.");
        if (purchase.Status != PurchaseStatus.Ordered)
            return (false, "Only purchases with status 'Ordered' can be edited.");

        var validation = await ValidateAsync(model);
        if (validation != null) return (false, validation);

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            purchase.SupplierId = model.SupplierId;
            purchase.PurchaseDate = model.PurchaseDate;
            purchase.Notes = model.Notes;
            purchase.TotalAmount = model.Lines.Sum(l => l.Quantity * l.UnitCost);

            var oldItems = await _db.PurchaseItems.Where(pi => pi.PurchaseId == id).ToListAsync();
            _db.PurchaseItems.RemoveRange(oldItems);
            await _db.SaveChangesAsync();

            foreach (var line in DedupLines(model.Lines))
            {
                _db.PurchaseItems.Add(new PurchaseItem
                {
                    PurchaseId = id,
                    IngredientId = line.IngredientId,
                    Quantity = line.Quantity,
                    UnitCost = line.UnitCost
                });
            }
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return (true, null);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync();
            return (false, "Could not update the purchase. Please try again.");
        }
    }

    /// <summary>Only while Ordered -> Cancelled. Never touches stock.</summary>
    public async Task<(bool Ok, string? Error)> CancelAsync(int id)
    {
        var purchase = await _db.Purchases.FirstOrDefaultAsync(p => p.Id == id);
        if (purchase == null) return (false, "Purchase not found.");
        if (purchase.Status != PurchaseStatus.Ordered)
            return (false, "Only 'Ordered' purchases can be cancelled.");

        purchase.Status = PurchaseStatus.Cancelled;
        await _db.SaveChangesAsync();
        return (true, null);
    }

    /// <summary>Only Ordered/Cancelled with zero stock transactions.</summary>
    public async Task<(bool Ok, string? Error)> DeleteAsync(int id)
    {
        var purchase = await _db.Purchases.FirstOrDefaultAsync(p => p.Id == id);
        if (purchase == null) return (false, "Purchase not found.");
        if (purchase.Status == PurchaseStatus.Received)
            return (false, "Cannot delete a received purchase - it already added stock. Stock reversal is not supported.");

        var txCount = await CountStockTransactionsAsync(id);
        if (txCount > 0)
            return (false, $"Cannot delete: this purchase produced {txCount} stock transaction(s).");

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var items = await _db.PurchaseItems.Where(pi => pi.PurchaseId == id).ToListAsync();
            _db.PurchaseItems.RemoveRange(items);
            _db.Purchases.Remove(purchase);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return (true, null);
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync();
            return (false, "Could not delete the purchase. Please try again.");
        }
    }

    /// <summary>
    /// Ordered -> Received + stock-in for every item, atomically, exactly once.
    /// </summary>
    public async Task<(bool Ok, string? Error)> ReceiveAsync(int id)
    {
        var conn = _db.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync();

        await using var tx = await _db.Database.BeginTransactionAsync();
        var dbTx = tx.GetDbTransaction();

        try
        {
            // 1) Lock the purchase row - serializes concurrent receives.
            PurchaseStatus lockedStatus;
            await using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = dbTx;
                cmd.CommandText = "SELECT Status FROM Purchases WHERE Id = @id FOR UPDATE";
                var p = cmd.CreateParameter();
                p.ParameterName = "@id";
                p.Value = id;
                cmd.Parameters.Add(p);
                await using var reader = await cmd.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                {
                    await tx.RollbackAsync();
                    return (false, "Purchase not found.");
                }
                lockedStatus = Enum.Parse<PurchaseStatus>(reader.GetString(0));
            }

            // 2) Exactly-once guard: status must still be Ordered.
            if (lockedStatus != PurchaseStatus.Ordered)
            {
                await tx.RollbackAsync();
                return (false, lockedStatus == PurchaseStatus.Received
                    ? "This purchase is already received."
                    : "This purchase is cancelled and cannot be received.");
            }

            // 3) Stock in every item through the Phase 6 inventory service
            //    (same ambient transaction, Reference = "PO-{id}").
            var items = await _db.PurchaseItems
                .Where(pi => pi.PurchaseId == id)
                .ToListAsync();
            var reference = $"PO-{id}";

            foreach (var item in items)
            {
                var result = await _inventory.StockInInTransactionAsync(
                    item.IngredientId, item.Quantity, reference,
                    $"Purchase #{id} received", tx);
                if (!result.Ok)
                {
                    await tx.RollbackAsync();
                    return (false, result.Error ?? "Could not add stock for an item.");
                }
            }

            // 4) Mark Received and commit - all or nothing.
            var purchase = await _db.Purchases.FirstAsync(p => p.Id == id);
            purchase.Status = PurchaseStatus.Received;
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return (true, null);
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    // ---------------------------------------------------------
    // Validation helpers
    // ---------------------------------------------------------

    /// <summary>
    /// Server-side validation: supplier exists+active, >=1 item, qty>0,
    /// unitCost>=0, no duplicate ingredients, all ingredients exist+active.
    /// </summary>
    private async Task<string?> ValidateAsync(PurchaseFormModel model)
    {
        var supplier = await _db.Suppliers
            .Where(s => s.Id == model.SupplierId)
            .Select(s => new { s.IsActive })
            .FirstOrDefaultAsync();
        if (supplier == null)
            return "Please select a valid supplier.";
        if (!supplier.IsActive)
            return "This supplier is inactive and cannot be used for new purchases.";

        var valid = model.Lines.Where(l => l.IngredientId > 0).ToList();
        if (valid.Count == 0)
            return "A purchase needs at least one item.";
        if (valid.Any(l => l.Quantity <= 0))
            return "Every item quantity must be greater than zero.";
        if (valid.Any(l => l.UnitCost < 0))
            return "Unit cost cannot be negative.";
        if (valid.Select(l => l.IngredientId).Distinct().Count() != valid.Count)
            return "The same ingredient cannot appear twice in one purchase.";

        var ids = valid.Select(l => l.IngredientId).ToList();
        var ingredients = await _db.Ingredients
            .Where(i => ids.Contains(i.Id))
            .Select(i => new { i.Id, i.IsActive })
            .ToListAsync();

        if (ingredients.Count != ids.Distinct().Count())
            return "One or more selected ingredients no longer exist.";
        if (ingredients.Any(i => !i.IsActive))
            return "One or more selected ingredients are inactive.";

        return null;
    }

    private static List<PurchaseLineInput> DedupLines(List<PurchaseLineInput> lines) =>
        lines.Where(l => l.IngredientId > 0 && l.Quantity > 0)
             .GroupBy(l => l.IngredientId)
             .Select(g => g.First())
             .ToList();
}
