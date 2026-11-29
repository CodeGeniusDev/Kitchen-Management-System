USE KitchenManagementDB;
GO

-- 1. STAFF EMAIL UNIQUE
IF NOT EXISTS (
    SELECT 1 FROM sys.key_constraints
    WHERE name = 'UQ_Staff_Email'
)
BEGIN
    ALTER TABLE Staff
    ADD CONSTRAINT UQ_Staff_Email UNIQUE (Email);
END
GO

-- 2. MENU ITEM PRICE VALIDATION
IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Menu_Item_Price'
)
BEGIN
    ALTER TABLE Menu_Item
    ADD CONSTRAINT CK_Menu_Item_Price
    CHECK (Price > 0);
END
GO

-- 3. INGREDIENT STOCK VALIDATION
IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Ingredient_Stock'
)
BEGIN
    ALTER TABLE Ingredient
    ADD CONSTRAINT CK_Ingredient_Stock
    CHECK (Stock_qty >= 0);
END
GO

-- 4. ORDER QUANTITY VALIDATION
IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Order_Details_Quantity'
)
BEGIN
    ALTER TABLE Order_Details
    ADD CONSTRAINT CK_Order_Details_Quantity
    CHECK (Quantity > 0);
END
GO

-- 5. INGREDIENT REQUIREMENT VALIDATION
IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Menu_Item_Ingredient_Qty'
)
BEGIN
    ALTER TABLE Menu_Item_Ingredient
    ADD CONSTRAINT CK_Menu_Item_Ingredient_Qty
    CHECK (Qty_needed > 0);
END
GO

-- 6. ORDER STATUS VALIDATION
IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_Orders_Status'
)
BEGIN
    ALTER TABLE Orders
    ADD CONSTRAINT CK_Orders_Status
    CHECK (
        Status IN (
            'Pending',
            'Cooking',
            'Ready',
            'Served',
            'Cancelled'
        )
    );
END
GO

-- 7. VERIFY TABLE DATA
SELECT * FROM Staff;
SELECT * FROM Supplier;
SELECT * FROM Menu_Item;
SELECT * FROM Ingredient;
SELECT * FROM Orders;
SELECT * FROM Order_Details;
SELECT * FROM Menu_Item_Ingredient;
GO

-- 8. VERIFY BILL VIEW
SELECT * FROM Order_Bill;
GO

-- 9. VERIFY FOREIGN KEYS
SELECT
    fk.name AS ForeignKeyName,
    OBJECT_NAME(fk.parent_object_id) AS TableName,
    OBJECT_NAME(fk.referenced_object_id) AS ReferencedTable
FROM sys.foreign_keys fk;
GO

-- 10. VERIFY CONSTRAINTS
SELECT
    name,
    type_desc
FROM sys.objects
WHERE type IN ('UQ', 'C', 'F', 'PK')
AND parent_object_id <> 0
ORDER BY name;
GO