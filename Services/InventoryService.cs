using System.Data;
using System.Data.Common;
using KitchenManagementSystem.Data;
using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace KitchenManagementSystem.Services;

/// <summary>
/// Inventory + stock transaction service.
///
/// STOCK CONSISTENCY RULE: every stock mutation goes through
/// ApplyStockMovementAsync - a single DB transaction that locks the
/// ingredient's inventory rows (SELECT ... FOR UPDATE), validates the
/// result is non-negative, writes the StockTransactions ledger row and
/// updates Inventories together. No other code may change stock.
///
/// Type mapping (schema CHECK allows Purchase|Sale|Adjustment|Wastage):
///   Stock In  -> Purchase    (Reference may hold e.g. "PO-1001")
///   Stock Out -> Sale        (Reference may hold e.g. "Order/Manual ref")
///   Adjust   -> Adjustment  (Quantity = |diff|, Reference = "ADJ:+" / "ADJ:-")
/// </summary>
public class InventoryService : IInventoryService
{
    private readonly KitchenDbContext _db;

    public InventoryService(KitchenDbContext db) => _db = db;

    // ---------------------------------------------------------
    // READS
    // ---------------------------------------------------------

    /// <summary>Stock per ingredient = SUM(Inventories.QuantityInStock); missing row = 0.</summary>
    private IQueryable<StockSum> StockSums() =>
        _db.Inventories
            .GroupBy(inv => inv.IngredientId)
            .Select(g => new StockSum { IngredientId = g.Key, Qty = g.Sum(x => x.QuantityInStock) });

    private sealed class StockSum
    {
        public int IngredientId { get; init; }
        public decimal? Qty { get; init; }
    }

    private static string StatusOf(decimal stock, decimal reorder) =>
        stock <= 0 ? "Out" : stock <= reorder ? "Low" : "InStock";

    private static string StatusLabel(string s) => s switch
    {
        "InStock" => "In stock",
        "Low" => "Low stock",
        "Out" => "Out of stock",
        _ => s
    };

    public async Task<StockSummary> GetSummaryAsync()
    {
        var baseQuery =
            from i in _db.Ingredients
            join s in StockSums() on i.Id equals s.IngredientId into sj
            from s in sj.DefaultIfEmpty()
            where i.IsActive
            select new { Stock = (decimal?)s.Qty ?? 0m, Reorder = i.ReorderLevel, Cost = i.CostPerUnit };

        var rows = await baseQuery.ToListAsync();
        return new StockSummary
        {
            TrackedCount = rows.Count,
            LowStockCount = rows.Count(r => r.Stock <= r.Reorder),
            OutOfStockCount = rows.Count(r => r.Stock <= 0),
            TotalStockValue = rows.Sum(r => r.Stock * r.Cost)
        };
    }

    public async Task<(List<StockOverviewItem> Items, int TotalCount)> SearchStockAsync(
        string? search, int? categoryId, string? stockStatus,
        string sort, int page, int pageSize)
    {
        var query =
            from i in _db.Ingredients
            join s in StockSums() on i.Id equals s.IngredientId into sj
            from s in sj.DefaultIfEmpty()
            where i.IsActive
            select new
            {
                Ingredient = i,
                CategoryName = i.Category != null ? i.Category.Name : null,
                StockNullable = (decimal?)s.Qty
            };

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(x => x.Ingredient.Name.Contains(search));

        if (categoryId is > 0)
            query = query.Where(x => x.Ingredient.CategoryId == categoryId);

        query = stockStatus switch
        {
            "out" => query.Where(x => (x.StockNullable ?? 0m) <= 0),
            "low" => query.Where(x => (x.StockNullable ?? 0m) > 0 && (x.StockNullable ?? 0m) <= x.Ingredient.ReorderLevel),
            "instock" => query.Where(x => (x.StockNullable ?? 0m) > x.Ingredient.ReorderLevel),
            _ => query
        };

        // Sort in SQL where EF can translate; value sorts fall back to stock sort.
        query = sort switch
        {
            "name_desc" => query.OrderByDescending(x => x.Ingredient.Name),
            "stock" => query.OrderBy(x => x.StockNullable ?? 0m),
            "stock_desc" => query.OrderByDescending(x => x.StockNullable ?? 0m),
            "value" => query.OrderByDescending(x => (x.StockNullable ?? 0m) * x.Ingredient.CostPerUnit),
            "value_asc" => query.OrderBy(x => (x.StockNullable ?? 0m) * x.Ingredient.CostPerUnit),
            _ => query.OrderBy(x => x.Ingredient.Name)
        };

        var total = await query.CountAsync();
        var rows = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var items = rows.Select(x =>
        {
            var stock = x.StockNullable ?? 0m;
            return new StockOverviewItem
            {
                IngredientId = x.Ingredient.Id,
                Name = x.Ingredient.Name,
                CategoryName = x.CategoryName,
                Unit = x.Ingredient.Unit,
                CostPerUnit = x.Ingredient.CostPerUnit,
                ReorderLevel = x.Ingredient.ReorderLevel,
                Stock = stock,
                StockStatus = StatusOf(stock, x.Ingredient.ReorderLevel)
            };
        }).ToList();

        return (items, total);
    }

    /// <summary>All active ingredients at/below reorder level (matches dashboard count).</summary>
    public async Task<List<StockOverviewItem>> GetLowStockAsync()
    {
        var query =
            from i in _db.Ingredients
            join s in StockSums() on i.Id equals s.IngredientId into sj
            from s in sj.DefaultIfEmpty()
            where i.IsActive && ((decimal?)s.Qty ?? 0m) <= i.ReorderLevel
            orderby ((decimal?)s.Qty ?? 0m)
            select new { Ingredient = i, StockNullable = (decimal?)s.Qty };

        var rows = await query.ToListAsync();
        return rows.Select(x =>
        {
            var stock = x.StockNullable ?? 0m;
            return new StockOverviewItem
            {
                IngredientId = x.Ingredient.Id,
                Name = x.Ingredient.Name,
                CategoryName = x.Ingredient.Category != null ? x.Ingredient.Category.Name : null,
                Unit = x.Ingredient.Unit,
                CostPerUnit = x.Ingredient.CostPerUnit,
                ReorderLevel = x.Ingredient.ReorderLevel,
                Stock = stock,
                StockStatus = StatusOf(stock, x.Ingredient.ReorderLevel)
            };
        }).ToList();
    }

    public async Task<List<SelectListCategory>> GetCategoriesAsync() =>
        await _db.Categories.OrderBy(c => c.Name)
            .Select(c => new SelectListCategory { Id = c.Id, Name = c.Name })
            .ToListAsync();

    public async Task<List<IngredientOption>> GetActiveIngredientsAsync()
    {
        var stocks = StockSums();
        var query =
            from i in _db.Ingredients
            join s in stocks on i.Id equals s.IngredientId into sj
            from s in sj.DefaultIfEmpty()
            where i.IsActive
            orderby i.Name
            select new IngredientOption
            {
                Id = i.Id,
                Name = i.Name,
                Unit = i.Unit,
                Stock = (decimal?)s.Qty ?? 0m
            };
        return await query.ToListAsync();
    }

    public async Task<(List<StockTransactionItem> Items, int TotalCount)> SearchTransactionsAsync(
        int? ingredientId, string? type, DateTime? dateFrom, DateTime? dateTo,
        string sort, int page, int pageSize)
    {
        var query =
            from t in _db.StockTransactions
            join i in _db.Ingredients on t.IngredientId equals i.Id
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
            };

        if (ingredientId is > 0)
            query = query.Where(x => x.IngredientId == ingredientId.Value);

        if (!string.IsNullOrWhiteSpace(type) && Enum.TryParse<TransactionType>(type, true, out var tt))
            query = query.Where(x => x.TransactionType == tt);

        // DateTime stored as UTC by convention (CreatedAt default is DB UTC_TIMESTAMP? -> app sets UtcNow)
        if (dateFrom.HasValue)
            query = query.Where(x => x.CreatedAt >= dateFrom.Value.Date);
        if (dateTo.HasValue)
            query = query.Where(x => x.CreatedAt < dateTo.Value.Date.AddDays(1));

        query = sort == "oldest"
            ? query.OrderBy(x => x.CreatedAt)
            : query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id);

        var total = await query.CountAsync();
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return (items, total);
    }

    public async Task<List<StockTransactionItem>> GetIngredientHistoryAsync(int ingredientId, int take = 20)
    {
        return await (
            from t in _db.StockTransactions
            join i in _db.Ingredients on t.IngredientId equals i.Id
            where t.IngredientId == ingredientId
            orderby t.CreatedAt descending, t.Id descending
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
            }).Take(take).ToListAsync();
    }

    /// <summary>
    /// Admin-only consistency report: stored SUM(Inventories) vs ledger
    /// reconstructed from StockTransactions (Purchase +, Sale/Wastage -, Adjustment by ADJ: sign).
    /// Read-only - never auto-fixes.
    /// </summary>
    public async Task<List<StockConsistencyItem>> GetConsistencyReportAsync()
    {
        var ingredients = await _db.Ingredients
            .Where(i => i.IsActive)
            .Select(i => new { i.Id, i.Name, i.Unit })
            .ToListAsync();

        var stocks = await StockSums().ToListAsync();
        var stockMap = stocks.ToDictionary(s => s.IngredientId, s => s.Qty);

        var txRows = await _db.StockTransactions
            .Select(t => new { t.IngredientId, t.TransactionType, t.Quantity, t.Reference })
            .ToListAsync();

        var ledger = new Dictionary<int, decimal>();
        foreach (var t in txRows)
        {
            var sign = t.TransactionType switch
            {
                TransactionType.Purchase => 1m,
                TransactionType.Sale or TransactionType.Wastage => -1m,
                TransactionType.Adjustment =>
                    (t.Reference ?? "").StartsWith("ADJ:-", StringComparison.OrdinalIgnoreCase) ? -1m : 1m,
                _ => 0m
            };
            ledger[t.IngredientId] = ledger.GetValueOrDefault(t.IngredientId) + sign * t.Quantity;
        }

        return ingredients.Select(i =>
        {
            var stored = stockMap.GetValueOrDefault(i.Id) ?? 0m;
            var led = ledger.GetValueOrDefault(i.Id);
            return new StockConsistencyItem
            {
                IngredientId = i.Id,
                Name = i.Name,
                Unit = i.Unit,
                StoredStock = stored,
                LedgerStock = led
            };
        }).OrderBy(x => x.Matches).ThenBy(x => x.Name).ToList();
    }

    public async Task<decimal> GetStockAsync(int ingredientId) =>
        await _db.Inventories.Where(i => i.IngredientId == ingredientId)
            .SumAsync(i => (decimal?)i.QuantityInStock) ?? 0m;

    // ---------------------------------------------------------
    // WRITES - single transactional core (see class doc)
    // ---------------------------------------------------------

    public Task<StockOpResult> StockInAsync(int ingredientId, decimal quantity,
        decimal? unitCost, string? reference, string? notes) =>
        ApplyStockMovementAsync(ingredientId, TransactionType.Purchase, quantity, quantity,
            reference, notes, unitCost);

    /// <summary>Stock In inside a caller-owned transaction (purchase receiving).</summary>
    public Task<StockOpResult> StockInInTransactionAsync(int ingredientId, decimal quantity,
        string? reference, string? notes, IDbContextTransaction ambientTx) =>
        ApplyStockMovementAsync(ingredientId, TransactionType.Purchase, quantity, quantity,
            reference, notes, null, ambientTx);

    /// <summary>
    /// Generic movement inside a caller-owned transaction. Sign map matches
    /// the consistency check exactly: Purchase/Adjustment = +qty,
    /// Sale/Wastage = -qty.
    /// </summary>
    public Task<StockOpResult> StockMovementInTransactionAsync(int ingredientId, TransactionType type,
        decimal quantity, string? reference, string? notes, IDbContextTransaction ambientTx)
    {
        var sign = type switch
        {
            TransactionType.Purchase or TransactionType.Adjustment => 1m,
            TransactionType.Sale or TransactionType.Wastage => -1m,
            _ => 0m
        };
        if (sign == 0m)
            return Task.FromResult(new StockOpResult(false, "Unsupported transaction type."));
        return ApplyStockMovementAsync(ingredientId, type, quantity, sign * quantity,
            reference, notes, null, ambientTx);
    }

    public Task<StockOpResult> StockOutAsync(int ingredientId, decimal quantity,
        string? reason, string? reference) =>
        ApplyStockMovementAsync(ingredientId, TransactionType.Sale, quantity, -quantity,
            reference, reason, null);

    /// <summary>
    /// Physical-count / correction adjustment. countedQuantity is the NEW
    /// absolute stock; the ledger records |difference| with sign in Reference.
    /// </summary>
    public async Task<StockOpResult> AdjustAsync(int ingredientId, decimal countedQuantity, string reason)
    {
        if (countedQuantity < 0)
            return new StockOpResult(false, "Counted quantity cannot be negative.");

        var current = await GetStockAsync(ingredientId);
        var delta = countedQuantity - current;
        if (delta == 0m)
            return new StockOpResult(false, "Counted quantity equals current stock - no adjustment needed.");

        var sign = delta > 0 ? "+" : "-";
        var notes = $"Physical count adjustment ({reason.Trim()})";
        return await ApplyStockMovementAsync(ingredientId, TransactionType.Adjustment,
            Math.Abs(delta), delta, $"ADJ:{sign}", notes, null);
    }

    /// <summary>
    /// THE central stock mutation. Everything stock-related MUST go through here.
    /// </summary>
    private async Task<StockOpResult> ApplyStockMovementAsync(
        int ingredientId, TransactionType type, decimal ledgerQuantity, decimal signedDelta,
        string? reference, string? notes, decimal? newUnitCost,
        IDbContextTransaction? ambientTx = null)
    {
        if (ingredientId <= 0)
            return new StockOpResult(false, "Invalid ingredient.");
        if (ledgerQuantity <= 0)
            return new StockOpResult(false, "Quantity must be greater than zero.");

        var conn = _db.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync();

        // Own transaction when standalone; reuse the caller's when ambient
        // (e.g. purchase receiving) - caller owns commit/rollback then.
        IDbContextTransaction? ownTx = null;
        DbTransaction tx;
        if (ambientTx != null)
        {
            tx = ambientTx.GetDbTransaction();
        }
        else
        {
            ownTx = await _db.Database.BeginTransactionAsync();
            tx = ownTx.GetDbTransaction();
        }

        try
        {
            // Ingredient must exist and be active.
            var ingredient = await _db.Ingredients
                .FirstOrDefaultAsync(i => i.Id == ingredientId);
            if (ingredient == null)
                return new StockOpResult(false, "Ingredient not found.");
            if (!ingredient.IsActive)
                return new StockOpResult(false, "This ingredient is inactive and cannot be restocked.");

            // Lock all inventory rows for this ingredient (InnoDB row locks).
            var rows = await LockInventoryRowsAsync(conn, tx, ingredientId);
            var current = rows.Sum(r => r.Quantity);
            var newStock = current + signedDelta;

            if (newStock < 0)
            {
                if (ownTx != null) await ownTx.RollbackAsync();
                return new StockOpResult(false,
                    $"Insufficient stock. Available: {current:N2} {ingredient.Unit}; requested: {Math.Abs(signedDelta):N2} {ingredient.Unit}.");
            }

            // Apply the signed delta across locked rows.
            await ApplyDeltaAsync(conn, tx, ingredientId, rows, signedDelta);

            // Ledger row (Quantity is always positive per CHECK constraint).
            _db.StockTransactions.Add(new StockTransaction
            {
                IngredientId = ingredientId,
                TransactionType = type,
                Quantity = ledgerQuantity,
                Reference = reference,
                Notes = notes,
                CreatedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();

            // Optional unit-cost update on Stock In (real Ingredients.CostPerUnit column).
            if (newUnitCost.HasValue && newUnitCost.Value >= 0 && newUnitCost.Value != ingredient.CostPerUnit)
            {
                ingredient.CostPerUnit = newUnitCost.Value;
                await _db.SaveChangesAsync();
            }

            if (ownTx != null) await ownTx.CommitAsync();
            return new StockOpResult(true, NewStock: newStock);
        }
        catch
        {
            if (ownTx != null) await ownTx.RollbackAsync();
            throw;
        }
        finally
        {
            if (ownTx != null) await ownTx.DisposeAsync();
        }
    }

    private sealed record InvRow(int Id, decimal Quantity);

    /// <summary>SELECT ... FOR UPDATE - serializes concurrent stock changes per ingredient.</summary>
    private static async Task<List<InvRow>> LockInventoryRowsAsync(
        DbConnection conn, DbTransaction tx, int ingredientId)
    {
        var rows = new List<InvRow>();
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText =
            "SELECT Id, QuantityInStock FROM Inventories WHERE IngredientId = @id ORDER BY Id FOR UPDATE";
        var p = cmd.CreateParameter();
        p.ParameterName = "@id";
        p.Value = ingredientId;
        cmd.Parameters.Add(p);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            rows.Add(new InvRow(reader.GetInt32(0), reader.GetDecimal(1)));
        return rows;
    }

    /// <summary>
    /// Distributes signedDelta across the locked inventory rows.
    /// Positive: added to the first row (or a new row if none exist).
    /// Negative: consumed row-by-row; guaranteed to fit because newStock >= 0.
    /// </summary>
    private static async Task ApplyDeltaAsync(
        DbConnection conn, DbTransaction tx, int ingredientId,
        List<InvRow> rows, decimal delta)
    {
        if (delta == 0m) return;

        if (rows.Count == 0)
        {
            // First-ever stock for this ingredient.
            await ExecuteAsync(conn, tx,
                "INSERT INTO Inventories (IngredientId, QuantityInStock) VALUES (@id, @qty)",
                ("@id", ingredientId), ("@qty", delta));
            return;
        }

        if (delta > 0)
        {
            await ExecuteAsync(conn, tx,
                "UPDATE Inventories SET QuantityInStock = QuantityInStock + @d WHERE Id = @id",
                ("@d", delta), ("@id", rows[0].Id));
            return;
        }

        // Negative delta: consume from rows in order.
        var remaining = -delta;
        foreach (var row in rows)
        {
            if (remaining <= 0) break;
            var take = Math.Min(row.Quantity, remaining);
            await ExecuteAsync(conn, tx,
                "UPDATE Inventories SET QuantityInStock = QuantityInStock - @d WHERE Id = @id",
                ("@d", take), ("@id", row.Id));
            remaining -= take;
        }
    }

    private static async Task ExecuteAsync(
        DbConnection conn, DbTransaction tx, string sql, params (string Name, object Value)[] ps)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (name, value) in ps)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = name;
            p.Value = value;
            cmd.Parameters.Add(p);
        }
        await cmd.ExecuteNonQueryAsync();
    }
}
