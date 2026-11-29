-- ============================================================
-- 03_InsertSampleData.sql
-- Inserts basic sample data so the app has something to show.
-- Run AFTER 02_CreateTables.sql.
-- All inserts run inside ONE transaction: either everything is
-- inserted or nothing is (keeps data consistent).
-- NOTE: PasswordHash below is a placeholder - replace with a real
--       hashed password when authentication is implemented.
-- ============================================================

USE kitchen_management;

START TRANSACTION;

-- ------------------------------------------------------------
-- Users
-- ------------------------------------------------------------
INSERT INTO Users (FullName, Username, Email, PasswordHash, Role, IsActive)
VALUES
    ('Admin User', 'admin', 'admin@kitchen.local', 'REPLACE_WITH_HASH', 'Admin', 1),
    ('Manager User', 'manager', 'manager@kitchen.local', 'REPLACE_WITH_HASH', 'Manager', 1);

-- ------------------------------------------------------------
-- Categories
-- ------------------------------------------------------------
INSERT INTO Categories (Name, Description) VALUES
    ('Vegetables', 'Fresh vegetables'),
    ('Fruits', 'Fresh fruits'),
    ('Dairy', 'Milk, cheese, butter, etc.'),
    ('Meat & Poultry', 'Raw meat and poultry'),
    ('Grains & Staples', 'Rice, flour, pasta, etc.'),
    ('Spices & Seasonings', 'Herbs, spices, salt, etc.'),
    ('Beverages', 'Drinks and juices');

-- ------------------------------------------------------------
-- Suppliers
-- ------------------------------------------------------------
INSERT INTO Suppliers (Name, ContactPerson, Phone, Email, Address) VALUES
    ('FreshFarm Supplies', 'John Doe', '0300-1234567', 'sales@freshfarm.pk', 'Lahore, Pakistan'),
    ('DairyPlus Distributors', 'Jane Smith', '0321-7654321', 'orders@dairyplus.pk', 'Karachi, Pakistan');

-- ------------------------------------------------------------
-- Ingredients (CategoryId references the inserts above)
-- ------------------------------------------------------------
INSERT INTO Ingredients (Name, CategoryId, Unit, CostPerUnit, ReorderLevel, IsActive) VALUES
    ('Tomato',        1, 'kg',     120.00, 10, 1),
    ('Onion',         1, 'kg',      80.00, 15, 1),
    ('Potato',        1, 'kg',      60.00, 20, 1),
    ('Apple',         2, 'kg',     180.00, 10, 1),
    ('Banana',        2, 'dozen',   240.00,  5, 1),
    ('Milk',          3, 'liter',   140.00, 10, 1),
    ('Chicken',       4, 'kg',     650.00, 10, 1),
    ('Beef',          4, 'kg',     1200.00, 5, 1),
    ('Basmati Rice',  5, 'kg',     320.00, 25, 1),
    ('Flour',         5, 'kg',     110.00, 20, 1),
    ('Salt',          6, 'kg',      50.00,  5, 1),
    ('Black Pepper',  6, 'kg',     900.00,  2, 1),
    ('Orange Juice',  7, 'liter',   220.00,  8, 1);

-- ------------------------------------------------------------
-- Inventories (IngredientId 1..13 in the same order as above)
-- ------------------------------------------------------------
INSERT INTO Inventories (IngredientId, QuantityInStock, Location) VALUES
    (1,  25.00, 'Main Store'),
    (2,  40.00, 'Main Store'),
    (3,  60.00, 'Main Store'),
    (4,  15.00, 'Main Store'),
    (5,   8.00, 'Main Store'),
    (6,  20.00, 'Cold Room'),
    (7,  18.00, 'Cold Room'),
    (8,  12.00, 'Cold Room'),
    (9,  50.00, 'Main Store'),
    (10, 35.00, 'Main Store'),
    (11, 10.00, 'Main Store'),
    (12,  3.00, 'Main Store'),
    (13, 12.00, 'Cold Room');

-- ------------------------------------------------------------
-- Recipes
-- ------------------------------------------------------------
INSERT INTO Recipes (Name, Description, PreparationTimeMinutes, ServingSize, SellingPrice, IsActive) VALUES
    ('Chicken Biryani', 'Spiced rice with chicken', 45, 1, 350.00, 1),
    ('Beef Karahi', 'Spicy beef curry', 40, 1, 500.00, 1),
    ('Fresh Fruit Salad', 'Mixed seasonal fruits', 10, 1, 150.00, 1),
    ('Tomato Soup', 'Creamy tomato soup', 20, 1, 180.00, 1);

-- ------------------------------------------------------------
-- RecipeIngredients
-- (RecipeId, IngredientId, Quantity)
-- ------------------------------------------------------------
INSERT INTO RecipeIngredients (RecipeId, IngredientId, Quantity) VALUES
    -- Chicken Biryani
    (1, 7, 0.30),   -- Chicken 300g
    (1, 9, 0.15),   -- Rice 150g
    (1, 1, 0.20),   -- Tomato 200g
    (1, 2, 0.10),   -- Onion 100g
    (1, 11, 0.02),  -- Salt 20g
    (1, 12, 0.01),  -- Black Pepper 10g
    -- Beef Karahi
    (2, 8, 0.30),   -- Beef 300g
    (2, 1, 0.25),   -- Tomato 250g
    (2, 2, 0.15),   -- Onion 150g
    (2, 6, 0.10),   -- Milk 100ml
    (2, 11, 0.02),  -- Salt 20g
    (2, 12, 0.02),  -- Black Pepper 20g
    -- Fruit Salad
    (3, 4, 0.20),   -- Apple 200g
    (3, 5, 0.20),   -- Banana 200g
    (3, 13, 0.20),  -- Orange Juice 200ml
    -- Tomato Soup
    (4, 1, 0.30),   -- Tomato 300g
    (4, 6, 0.20),   -- Milk 200ml
    (4, 11, 0.01);  -- Salt 10g

-- ------------------------------------------------------------
-- Customers
-- ------------------------------------------------------------
INSERT INTO Customers (Name, Phone, Email, Address) VALUES
    ('Ali Khan',   '0300-1112233', 'ali@example.com', 'Lahore'),
    ('Sara Ahmed', '0321-4445566', 'sara@example.com', 'Karachi');

-- ------------------------------------------------------------
-- Orders + OrderItems
-- ------------------------------------------------------------
INSERT INTO Orders (CustomerId, OrderDate, TotalAmount, Status, Notes) VALUES
    (1, NOW(), 850.00, 'Completed', 'Dine-in'),
    (NULL, NOW(), 350.00, 'Pending', 'Takeaway - walk-in');

INSERT INTO OrderItems (OrderId, RecipeId, Quantity, UnitPrice) VALUES
    (1, 1, 1, 350.00),
    (1, 3, 1, 150.00),
    (1, 4, 2, 180.00),
    (2, 1, 1, 350.00);

-- ------------------------------------------------------------
-- Purchases + PurchaseItems
-- ------------------------------------------------------------
INSERT INTO Purchases (SupplierId, PurchaseDate, TotalAmount, Status, Notes) VALUES
    (1, NOW(), 5400.00, 'Received', 'Weekly vegetable order'),
    (2, NOW(), 2800.00, 'Ordered', 'Dairy restock');

INSERT INTO PurchaseItems (PurchaseId, IngredientId, Quantity, UnitCost) VALUES
    (1, 1, 20, 120.00),
    (1, 2, 30, 80.00),
    (1, 3, 40, 60.00),
    (1, 9, 25, 320.00),
    (1, 10, 30, 110.00),
    (2, 6, 20, 140.00);

-- ------------------------------------------------------------
-- StockTransactions (history for the inventory above)
-- ------------------------------------------------------------
INSERT INTO StockTransactions (IngredientId, TransactionType, Quantity, Reference, Notes, CreatedAt) VALUES
    (1,  'Purchase', 20,   'PO-1',  'Weekly vegetable order', NOW()),
    (9,  'Purchase', 25,   'PO-1',  'Weekly vegetable order', NOW()),
    (6,  'Purchase', 20,   'PO-2',  'Dairy restock', NOW()),
    (7,  'Sale',     0.30, 'ORD-1', 'Chicken Biryani', NOW()),
    (1,  'Sale',     0.20, 'ORD-1', 'Chicken Biryani', NOW());

COMMIT;

SELECT 'Sample data inserted successfully.' AS message;
