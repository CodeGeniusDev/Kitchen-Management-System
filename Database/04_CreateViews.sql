-- ============================================================
-- 04_CreateViews.sql
-- Creates helper views for common reports/queries.
-- Views are read-only and always reflect current table data.
-- Run AFTER 02_CreateTables.sql (works with or without sample data).
-- Safe to re-run: drops and recreates each view.
-- ============================================================

USE kitchen_management;

-- ------------------------------------------------------------
-- LowStockIngredients: ingredients at or below their reorder level.
-- Useful for the Inventory / Dashboard "low stock" alerts.
-- ------------------------------------------------------------
DROP VIEW IF EXISTS vw_LowStockIngredients;
CREATE VIEW vw_LowStockIngredients AS
SELECT
    i.Id            AS IngredientId,
    i.Name          AS IngredientName,
    i.Unit,
    c.Name          AS CategoryName,
    COALESCE(inv.QuantityInStock, 0) AS QuantityInStock,
    i.ReorderLevel
FROM Ingredients i
LEFT JOIN Categories c
    ON c.Id = i.CategoryId
LEFT JOIN Inventories inv
    ON inv.IngredientId = i.Id
WHERE i.IsActive = 1
  AND COALESCE(inv.QuantityInStock, 0) <= i.ReorderLevel;

-- ------------------------------------------------------------
-- OrderSummary: each order with its computed total and item count.
-- (Replaces the Order_Bill view idea from the old SQL Server draft.)
-- ------------------------------------------------------------
DROP VIEW IF EXISTS vw_OrderSummary;
CREATE VIEW vw_OrderSummary AS
SELECT
    o.Id            AS OrderId,
    o.OrderDate,
    o.Status,
    o.TotalAmount,
    cu.Name         AS CustomerName,
    COUNT(oi.Id)    AS ItemCount
FROM Orders o
LEFT JOIN Customers cu
    ON cu.Id = o.CustomerId
LEFT JOIN OrderItems oi
    ON oi.OrderId = o.Id
GROUP BY
    o.Id, o.OrderDate, o.Status, o.TotalAmount, cu.Name;

-- ------------------------------------------------------------
-- RecipeCost: estimated ingredient cost per recipe serving.
-- Cost = SUM(RecipeIngredients.Quantity * Ingredients.CostPerUnit)
-- ------------------------------------------------------------
DROP VIEW IF EXISTS vw_RecipeCost;
CREATE VIEW vw_RecipeCost AS
SELECT
    r.Id            AS RecipeId,
    r.Name          AS RecipeName,
    r.SellingPrice,
    COALESCE(SUM(ri.Quantity * i.CostPerUnit), 0) AS EstimatedCost,
    r.SellingPrice - COALESCE(SUM(ri.Quantity * i.CostPerUnit), 0) AS EstimatedProfit
FROM Recipes r
LEFT JOIN RecipeIngredients ri
    ON ri.RecipeId = r.Id
LEFT JOIN Ingredients i
    ON i.Id = ri.IngredientId
WHERE r.IsActive = 1
GROUP BY
    r.Id, r.Name, r.SellingPrice;

SELECT 'Views created successfully.' AS message;
