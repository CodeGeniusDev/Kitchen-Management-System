USE KitchenManagementDB;
GO

-- 1. STAFF TABLE

IF OBJECT_ID('dbo.Staff', 'U') IS NULL
BEGIN
    CREATE TABLE Staff
    (
        Staff_id INT PRIMARY KEY IDENTITY(1,1),
        Name VARCHAR(100) NOT NULL,
        Role VARCHAR(50) NOT NULL,
        Email VARCHAR(100) NOT NULL
    );
END
GO


-- 2. SUPPLIER TABLE

IF OBJECT_ID('dbo.Supplier', 'U') IS NULL
BEGIN
    CREATE TABLE Supplier
    (
        Sup_id INT PRIMARY KEY IDENTITY(1,1),
        Sup_name VARCHAR(100) NOT NULL,
        Phone VARCHAR(20) NOT NULL
    );
END
GO


-- 3. MENU_ITEM TABLE

IF OBJECT_ID('dbo.Menu_Item', 'U') IS NULL
BEGIN
    CREATE TABLE Menu_Item
    (
        Item_id INT PRIMARY KEY IDENTITY(1,1),
        Item_name VARCHAR(100) NOT NULL,
        Price DECIMAL(10,2) NOT NULL
    );
END
GO


-- 4. INGREDIENT TABLE

IF OBJECT_ID('dbo.Ingredient', 'U') IS NULL
BEGIN
    CREATE TABLE Ingredient
    (
        Ing_id INT PRIMARY KEY IDENTITY(1,1),
        Ing_name VARCHAR(100) NOT NULL,
        Unit VARCHAR(30) NOT NULL,
        Stock_qty DECIMAL(10,2) NOT NULL DEFAULT 0,
        Sup_id INT NOT NULL,

        FOREIGN KEY (Sup_id)
        REFERENCES Supplier(Sup_id)
    );
END
GO


-- 5. ORDERS TABLE

IF OBJECT_ID('dbo.Orders', 'U') IS NULL
BEGIN
    CREATE TABLE Orders
    (
        Order_id INT PRIMARY KEY IDENTITY(1,1),
        Status VARCHAR(30) NOT NULL DEFAULT 'Pending',
        Order_date DATETIME NOT NULL DEFAULT GETDATE(),
        Staff_id INT NOT NULL,

        FOREIGN KEY (Staff_id)
        REFERENCES Staff(Staff_id)
    );
END
GO


-- 6. ORDER_DETAILS TABLE

IF OBJECT_ID('dbo.Order_Details', 'U') IS NULL
BEGIN
    CREATE TABLE Order_Details
    (
        Order_id INT NOT NULL,
        Item_id INT NOT NULL,
        Quantity INT NOT NULL,

        PRIMARY KEY (Order_id, Item_id),

        FOREIGN KEY (Order_id)
        REFERENCES Orders(Order_id),

        FOREIGN KEY (Item_id)
        REFERENCES Menu_Item(Item_id)
    );
END
GO


-- 7. MENU_ITEM_INGREDIENT TABLE

IF OBJECT_ID('dbo.Menu_Item_Ingredient', 'U') IS NULL
BEGIN
    CREATE TABLE Menu_Item_Ingredient
    (
        Item_id INT NOT NULL,
        Ing_id INT NOT NULL,
        Qty_needed DECIMAL(10,2) NOT NULL,

        PRIMARY KEY (Item_id, Ing_id),

        FOREIGN KEY (Item_id)
        REFERENCES Menu_Item(Item_id),

        FOREIGN KEY (Ing_id)
        REFERENCES Ingredient(Ing_id)
    );
END
GO


-- 8. VIEW FOR ORDER TOTAL

IF OBJECT_ID('dbo.Order_Bill', 'V') IS NULL
BEGIN
    EXEC('
        CREATE VIEW dbo.Order_Bill AS
        SELECT
            O.Order_id,
            O.Order_date,
            O.Status,
            O.Staff_id,
            ISNULL(
                SUM(OD.Quantity * MI.Price),
                0
            ) AS Total_amount
        FROM dbo.Orders O
        LEFT JOIN dbo.Order_Details OD
            ON O.Order_id = OD.Order_id
        LEFT JOIN dbo.Menu_Item MI
            ON OD.Item_id = MI.Item_id
        GROUP BY
            O.Order_id,
            O.Order_date,
            O.Status,
            O.Staff_id;
    ');
END
GO


-- 9. CHECK ALL TABLES

SELECT TABLE_NAME
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_TYPE = 'BASE TABLE'
ORDER BY TABLE_NAME;
GO