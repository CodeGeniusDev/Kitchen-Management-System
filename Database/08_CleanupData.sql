-- ============================================================
-- 08_CleanupData.sql
-- Optional, one-time cleanup for the real demo database.
--
-- Run only after taking a fresh mysqldump backup.
-- This script is intentionally separate from the fresh setup scripts.
-- It changes data only; it never changes schema.
-- It is safe to re-run: exact rows are targeted and mismatches are
-- recalculated before opening-balance adjustments are inserted.
-- ============================================================

USE kitchen_management;

-- ------------------------------------------------------------
-- PREVIEW: rows and totals that this script will change.
-- Run this block before START TRANSACTION.
-- ------------------------------------------------------------

SELECT 'Users to deactivate' AS preview, Id, Username, FullName, Email, Role, IsActive
FROM Users
WHERE IsActive = 1
  AND (
      PasswordHash = 'REPLACE_WITH_HASH'
      OR Username IN ('testx', 'staff1', 'manager2')
  )
ORDER BY Id;

SELECT 'Test orders to delete' AS preview, Id, CustomerId, Status, Notes
FROM Orders
WHERE Id IN (3, 4, 5)
  AND Status = 'Cancelled'
  AND (
      LOWER(Notes) LIKE '%test%'
      OR LOWER(Notes) = 'edited order'
  )
ORDER BY Id;

SELECT 'Test purchases to delete' AS preview, Id, SupplierId, Status, Notes
FROM Purchases
WHERE Id IN (3, 5)
  AND Status = 'Received'
  AND (
      Notes = 'concurrency test purchase'
      OR Notes = 'edit test updated'
  )
ORDER BY Id;

SELECT 'Demo supplier to delete' AS preview, Id, Name, Email, Address, IsActive
FROM Suppliers
WHERE Id = 4
  AND Name = 'demo'
  AND NOT EXISTS (
      SELECT 1 FROM Purchases WHERE SupplierId = 4
  );

SELECT 'Test ledger rows to delete' AS preview,
       Id, IngredientId, TransactionType, Quantity, Reference, Notes
FROM StockTransactions
WHERE Reference IN (
    'CSV-INJ-TEST',
    'PO-3', 'PO-5',
    'ORD-3', 'ORD-3:REV',
    'ORD-4', 'ORD-4:REV',
    'ORD-5', 'ORD-5:REV'
)
ORDER BY Id;

SELECT 'Unreferenced test ledger rows to delete' AS preview,
       Id, IngredientId, TransactionType, Quantity, Reference, Notes
FROM StockTransactions
WHERE Id IN (7, 9, 10)
  AND Reference IS NULL
  AND Notes IN ('Used in kitchen', 'concurrent A', 'atomicity test')
ORDER BY Id;

SELECT 'Purchase 1 header mismatch' AS preview,
       p.Id,
       p.TotalAmount AS stored_total,
       SUM(pi.Quantity * pi.UnitCost) AS line_total,
       p.TotalAmount - SUM(pi.Quantity * pi.UnitCost) AS difference
FROM Purchases p
JOIN PurchaseItems pi ON pi.PurchaseId = p.Id
WHERE p.Id = 1
GROUP BY p.Id, p.TotalAmount
HAVING p.TotalAmount <> SUM(pi.Quantity * pi.UnitCost);

-- Stock mismatches after test ledger rows are removed.
SELECT 'Opening balance adjustments needed' AS preview,
       i.Id AS IngredientId,
       i.Name,
       inv.QuantityInStock AS stored_stock,
       COALESCE(SUM(
           CASE
               WHEN t.TransactionType = 'Purchase' THEN t.Quantity
               WHEN t.TransactionType = 'Adjustment'
                    AND t.Reference = 'ADJ:-' THEN -t.Quantity
               WHEN t.TransactionType = 'Adjustment' THEN t.Quantity
               WHEN t.TransactionType IN ('Sale', 'Wastage') THEN -t.Quantity
               ELSE 0
           END
       ), 0) AS ledger_after_test_cleanup,
       inv.QuantityInStock - COALESCE(SUM(
           CASE
               WHEN t.TransactionType = 'Purchase' THEN t.Quantity
               WHEN t.TransactionType = 'Adjustment'
                    AND t.Reference = 'ADJ:-' THEN -t.Quantity
               WHEN t.TransactionType = 'Adjustment' THEN t.Quantity
               WHEN t.TransactionType IN ('Sale', 'Wastage') THEN -t.Quantity
               ELSE 0
           END
       ), 0) AS adjustment_needed
FROM Ingredients i
JOIN Inventories inv ON inv.IngredientId = i.Id
LEFT JOIN StockTransactions t
       ON t.IngredientId = i.Id
      AND (
          t.Reference IS NULL
          OR t.Reference NOT IN (
              'CSV-INJ-TEST',
              'PO-3', 'PO-5',
              'ORD-3', 'ORD-3:REV',
              'ORD-4', 'ORD-4:REV',
              'ORD-5', 'ORD-5:REV'
          )
      )
GROUP BY i.Id, i.Name, inv.QuantityInStock
HAVING inv.QuantityInStock <> COALESCE(SUM(
           CASE
               WHEN t.TransactionType = 'Purchase' THEN t.Quantity
               WHEN t.TransactionType = 'Adjustment'
                    AND t.Reference = 'ADJ:-' THEN -t.Quantity
               WHEN t.TransactionType = 'Adjustment' THEN t.Quantity
               WHEN t.TransactionType IN ('Sale', 'Wastage') THEN -t.Quantity
               ELSE 0
           END
       ), 0)
ORDER BY i.Id;

-- The current database has no test-named customer or ingredient rows.
-- If a future copy contains one, inspect it and use a clearly
-- labelled optional block below only after confirming it has no
-- important references.

-- ------------------------------------------------------------
-- CLEANUP TRANSACTION
-- ------------------------------------------------------------

START TRANSACTION;

-- This guard prevents the cleanup from proceeding if there is no
-- active, real Admin account. The current database has one: abdullah.
SET @cleanup_allowed := (
    SELECT COUNT(*)
    FROM Users
    WHERE Role = 'Admin'
      AND IsActive = 1
      AND PasswordHash <> 'REPLACE_WITH_HASH'
      AND Username NOT IN ('testx', 'staff1', 'manager2')
);

-- Deactivate placeholder and test accounts. No password is set.
UPDATE Users u
JOIN (SELECT @cleanup_allowed AS allowed) guard
  ON guard.allowed > 0
SET u.IsActive = 0
WHERE u.IsActive = 1
  AND (
      u.PasswordHash = 'REPLACE_WITH_HASH'
      OR u.Username IN ('testx', 'staff1', 'manager2')
  );

-- Remove test order lines and their cancelled test orders.
DELETE oi
FROM OrderItems oi
JOIN (SELECT @cleanup_allowed AS allowed) guard
  ON guard.allowed > 0
WHERE oi.OrderId IN (3, 4, 5);

DELETE o
FROM Orders o
JOIN (SELECT @cleanup_allowed AS allowed) guard
  ON guard.allowed > 0
WHERE o.Id IN (3, 4, 5)
  AND o.Status = 'Cancelled'
  AND (
      LOWER(o.Notes) LIKE '%test%'
      OR LOWER(o.Notes) = 'edited order'
  );

-- Remove test purchase lines and their received test purchases.
DELETE pi
FROM PurchaseItems pi
JOIN (SELECT @cleanup_allowed AS allowed) guard
  ON guard.allowed > 0
WHERE pi.PurchaseId IN (3, 5);

DELETE p
FROM Purchases p
JOIN (SELECT @cleanup_allowed AS allowed) guard
  ON guard.allowed > 0
WHERE p.Id IN (3, 5)
  AND p.Status = 'Received'
  AND (
      p.Notes = 'concurrency test purchase'
      OR p.Notes = 'edit test updated'
  );

-- Remove the unreferenced demo supplier.
DELETE s
FROM Suppliers s
JOIN (SELECT @cleanup_allowed AS allowed) guard
  ON guard.allowed > 0
WHERE s.Id = 4
  AND s.Name = 'demo'
  AND NOT EXISTS (
      SELECT 1 FROM Purchases WHERE SupplierId = 4
  );

-- Remove test-only stock movements and CSV injection test rows.
DELETE t
FROM StockTransactions t
JOIN (SELECT @cleanup_allowed AS allowed) guard
  ON guard.allowed > 0
WHERE t.Reference IN (
    'CSV-INJ-TEST',
    'PO-3', 'PO-5',
    'ORD-3', 'ORD-3:REV',
    'ORD-4', 'ORD-4:REV',
    'ORD-5', 'ORD-5:REV'
);

-- Remove the three clearly test-only movements that have no reference.
DELETE t
FROM StockTransactions t
JOIN (SELECT @cleanup_allowed AS allowed) guard
  ON guard.allowed > 0
WHERE t.Id IN (7, 9, 10)
  AND t.Reference IS NULL
  AND t.Notes IN ('Used in kitchen', 'concurrent A', 'atomicity test');

-- Fix Purchase 1's header to the exact sum of its lines.
UPDATE Purchases p
JOIN (
    SELECT PurchaseId, SUM(Quantity * UnitCost) AS line_total
    FROM PurchaseItems
    GROUP BY PurchaseId
) totals ON totals.PurchaseId = p.Id
JOIN (SELECT @cleanup_allowed AS allowed) guard
  ON guard.allowed > 0
SET p.TotalAmount = totals.line_total
WHERE p.Id = 1
  AND p.TotalAmount <> totals.line_total;

-- Add exactly one opening-balance adjustment per mismatching ingredient.
-- Quantity is always positive; sign is carried by Reference.
INSERT INTO StockTransactions (
    IngredientId,
    TransactionType,
    Quantity,
    Reference,
    Notes,
    CreatedAt
)
SELECT
    i.Id,
    'Adjustment',
    ABS(inv.QuantityInStock - COALESCE(SUM(
        CASE
            WHEN t.TransactionType = 'Purchase' THEN t.Quantity
            WHEN t.TransactionType = 'Adjustment'
                 AND t.Reference = 'ADJ:-' THEN -t.Quantity
            WHEN t.TransactionType = 'Adjustment' THEN t.Quantity
            WHEN t.TransactionType IN ('Sale', 'Wastage') THEN -t.Quantity
            ELSE 0
        END
    ), 0)),
    CASE
        WHEN inv.QuantityInStock - COALESCE(SUM(
            CASE
                WHEN t.TransactionType = 'Purchase' THEN t.Quantity
                WHEN t.TransactionType = 'Adjustment'
                     AND t.Reference = 'ADJ:-' THEN -t.Quantity
                WHEN t.TransactionType = 'Adjustment' THEN t.Quantity
                WHEN t.TransactionType IN ('Sale', 'Wastage') THEN -t.Quantity
                ELSE 0
            END
        ), 0) > 0 THEN 'ADJ:+'
        ELSE 'ADJ:-'
    END,
    'Opening balance (data cleanup)',
    CURRENT_TIMESTAMP()
FROM Ingredients i
JOIN Inventories inv ON inv.IngredientId = i.Id
LEFT JOIN StockTransactions t ON t.IngredientId = i.Id
JOIN (SELECT @cleanup_allowed AS allowed) guard
  ON guard.allowed > 0
GROUP BY i.Id, inv.QuantityInStock
HAVING inv.QuantityInStock <> COALESCE(SUM(
    CASE
        WHEN t.TransactionType = 'Purchase' THEN t.Quantity
        WHEN t.TransactionType = 'Adjustment'
             AND t.Reference = 'ADJ:-' THEN -t.Quantity
        WHEN t.TransactionType = 'Adjustment' THEN t.Quantity
        WHEN t.TransactionType IN ('Sale', 'Wastage') THEN -t.Quantity
        ELSE 0
    END
), 0);

COMMIT;

-- ------------------------------------------------------------
-- VERIFICATION: all rows should be zero except active_real_admins.
-- ------------------------------------------------------------

SELECT 'test_users_active' AS check_name,
       COUNT(*) AS result
FROM Users
WHERE IsActive = 1
  AND (
      PasswordHash = 'REPLACE_WITH_HASH'
      OR Username IN ('testx', 'staff1', 'manager2')
  );

SELECT 'test_orders_remaining' AS check_name,
       COUNT(*) AS result
FROM Orders
WHERE Id IN (3, 4, 5);

SELECT 'test_purchases_remaining' AS check_name,
       COUNT(*) AS result
FROM Purchases
WHERE Id IN (3, 5);

SELECT 'demo_supplier_remaining' AS check_name,
       COUNT(*) AS result
FROM Suppliers
WHERE Id = 4 AND Name = 'demo';

SELECT 'csv_injection_rows_remaining' AS check_name,
       COUNT(*) AS result
FROM StockTransactions
WHERE Reference = 'CSV-INJ-TEST';

SELECT 'purchase_1_mismatch_count' AS check_name,
       COUNT(*) AS result
FROM (
    SELECT p.Id
    FROM Purchases p
    JOIN PurchaseItems pi ON pi.PurchaseId = p.Id
    WHERE p.Id = 1
    GROUP BY p.Id, p.TotalAmount
    HAVING p.TotalAmount <> SUM(pi.Quantity * pi.UnitCost)
) mismatches;

SELECT 'stock_mismatch_count' AS check_name,
       COUNT(*) AS result
FROM (
    SELECT i.Id,
           inv.QuantityInStock - COALESCE(SUM(
               CASE
                   WHEN t.TransactionType = 'Purchase' THEN t.Quantity
                   WHEN t.TransactionType = 'Adjustment'
                        AND t.Reference = 'ADJ:-' THEN -t.Quantity
                   WHEN t.TransactionType = 'Adjustment' THEN t.Quantity
                   WHEN t.TransactionType IN ('Sale', 'Wastage') THEN -t.Quantity
                   ELSE 0
               END
           ), 0) AS difference
    FROM Ingredients i
    JOIN Inventories inv ON inv.IngredientId = i.Id
    LEFT JOIN StockTransactions t ON t.IngredientId = i.Id
    GROUP BY i.Id, inv.QuantityInStock
    HAVING difference <> 0
) mismatches;

SELECT 'active_real_admins' AS check_name,
       COUNT(*) AS result
FROM Users
WHERE Role = 'Admin'
  AND IsActive = 1
  AND PasswordHash <> 'REPLACE_WITH_HASH'
  AND Username NOT IN ('testx', 'staff1', 'manager2');

SELECT 'negative_stock_rows' AS check_name,
       COUNT(*) AS result
FROM Inventories
WHERE QuantityInStock < 0;

SELECT 'stock_movements_without_reference' AS check_name,
       COUNT(*) AS result
FROM StockTransactions
WHERE Reference IS NULL OR TRIM(Reference) = '';

-- OPTIONAL / UNCERTAIN (commented out):
-- If a future copy has test-named customers or ingredients, inspect
-- references first. Delete only confirmed test rows with no important
-- references. Do not enable this block blindly.
--
-- DELETE FROM Customers
-- WHERE Id = <CONFIRMED_TEST_CUSTOMER_ID>
--   AND NOT EXISTS (
--       SELECT 1 FROM Orders WHERE CustomerId = <CONFIRMED_TEST_CUSTOMER_ID>
--   );
--
-- DELETE FROM Ingredients
-- WHERE Id = <CONFIRMED_TEST_INGREDIENT_ID>
--   AND NOT EXISTS (
--       SELECT 1 FROM Inventories WHERE IngredientId = <CONFIRMED_TEST_INGREDIENT_ID>
--   )
--   AND NOT EXISTS (
--       SELECT 1 FROM RecipeIngredients WHERE IngredientId = <CONFIRMED_TEST_INGREDIENT_ID>
--   )
--   AND NOT EXISTS (
--       SELECT 1 FROM PurchaseItems WHERE IngredientId = <CONFIRMED_TEST_INGREDIENT_ID>
--   )
--   AND NOT EXISTS (
--       SELECT 1 FROM StockTransactions WHERE IngredientId = <CONFIRMED_TEST_INGREDIENT_ID>
--   );
