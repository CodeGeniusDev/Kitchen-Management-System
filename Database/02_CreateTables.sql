-- ============================================================
-- 02_CreateTables.sql
-- Creates all tables for the Kitchen Management System.
-- Run AFTER 01_CreateDatabase.sql.
-- Engine: InnoDB | Charset: utf8mb4
-- Tables are created in dependency order so inline FOREIGN KEYs work.
-- CHECK constraints enforce basic data integrity (MySQL 8.0.16+).
-- ============================================================

USE kitchen_management;

-- ------------------------------------------------------------
-- Users: system users (admin, manager, staff)
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS Users (
    Id              INT AUTO_INCREMENT PRIMARY KEY,
    FullName        VARCHAR(100)  NOT NULL,
    Username        VARCHAR(50)   NOT NULL,
    Email           VARCHAR(150)  NOT NULL,
    PasswordHash    VARCHAR(255)  NOT NULL,               -- never store plain text
    Role            VARCHAR(20)   NOT NULL DEFAULT 'Staff'
                    CHECK (Role IN ('Admin', 'Manager', 'Staff')),
    IsActive        TINYINT(1)    NOT NULL DEFAULT 1,
    CreatedAt       DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY UX_Users_Username (Username),
    UNIQUE KEY UX_Users_Email (Email)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- Categories: ingredient categories
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS Categories (
    Id              INT AUTO_INCREMENT PRIMARY KEY,
    Name            VARCHAR(100)  NOT NULL,
    Description     VARCHAR(255)  NULL,
    UNIQUE KEY UX_Categories_Name (Name)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- Suppliers
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS Suppliers (
    Id              INT AUTO_INCREMENT PRIMARY KEY,
    Name            VARCHAR(150)  NOT NULL,
    ContactPerson   VARCHAR(100)  NULL,
    Phone           VARCHAR(30)   NULL,
    Email           VARCHAR(150)  NULL,
    Address         TEXT          NULL,
    IsActive        TINYINT(1)    NOT NULL DEFAULT 1
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- Ingredients
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS Ingredients (
    Id              INT AUTO_INCREMENT PRIMARY KEY,
    Name            VARCHAR(150)  NOT NULL,
    CategoryId      INT           NOT NULL,
    Unit            VARCHAR(20)   NOT NULL,               -- kg, liter, piece, etc.
    CostPerUnit     DECIMAL(18,2) NOT NULL DEFAULT 0
                    CHECK (CostPerUnit >= 0),
    ReorderLevel    DECIMAL(18,2) NOT NULL DEFAULT 0
                    CHECK (ReorderLevel >= 0),
    IsActive        TINYINT(1)    NOT NULL DEFAULT 1,
    CONSTRAINT FK_Ingredients_Categories
        FOREIGN KEY (CategoryId) REFERENCES Categories (Id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- Inventories: current stock per ingredient/location
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS Inventories (
    Id              INT AUTO_INCREMENT PRIMARY KEY,
    IngredientId    INT           NOT NULL,
    QuantityInStock DECIMAL(18,2) NOT NULL DEFAULT 0
                    CHECK (QuantityInStock >= 0),        -- prevents negative stock
    Location        VARCHAR(100)  NULL,                    -- e.g. "Main Store"
    LastUpdated     DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP
                                ON UPDATE CURRENT_TIMESTAMP,
    CONSTRAINT FK_Inventories_Ingredients
        FOREIGN KEY (IngredientId) REFERENCES Ingredients (Id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- StockTransactions: every stock in/out movement
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS StockTransactions (
    Id              INT AUTO_INCREMENT PRIMARY KEY,
    IngredientId    INT           NOT NULL,
    TransactionType VARCHAR(20)   NOT NULL                -- Purchase | Sale | Adjustment | Wastage
                    CHECK (TransactionType IN ('Purchase', 'Sale', 'Adjustment', 'Wastage')),
    Quantity        DECIMAL(18,2) NOT NULL
                    CHECK (Quantity > 0),
    Reference       VARCHAR(100)  NULL,                    -- e.g. purchase/order number
    Notes           TEXT          NULL,
    CreatedAt       DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT FK_StockTransactions_Ingredients
        FOREIGN KEY (IngredientId) REFERENCES Ingredients (Id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- Recipes (menu items / dishes)
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS Recipes (
    Id                      INT AUTO_INCREMENT PRIMARY KEY,
    Name                    VARCHAR(150)  NOT NULL,
    Description             TEXT          NULL,
    PreparationTimeMinutes  INT           NOT NULL DEFAULT 0
                            CHECK (PreparationTimeMinutes >= 0),
    ServingSize             DECIMAL(18,2) NOT NULL DEFAULT 1
                            CHECK (ServingSize > 0),
    SellingPrice            DECIMAL(18,2) NOT NULL DEFAULT 0
                            CHECK (SellingPrice >= 0),
    IsActive                TINYINT(1)    NOT NULL DEFAULT 1
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- RecipeIngredients: join table recipe <-> ingredient
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS RecipeIngredients (
    Id              INT AUTO_INCREMENT PRIMARY KEY,
    RecipeId        INT           NOT NULL,
    IngredientId    INT           NOT NULL,
    Quantity        DECIMAL(18,2) NOT NULL
                    CHECK (Quantity > 0),
    CONSTRAINT FK_RecipeIngredients_Recipes
        FOREIGN KEY (RecipeId) REFERENCES Recipes (Id),
    CONSTRAINT FK_RecipeIngredients_Ingredients
        FOREIGN KEY (IngredientId) REFERENCES Ingredients (Id),
    UNIQUE KEY UX_RecipeIngredients_Recipe_Ingredient (RecipeId, IngredientId)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- Customers
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS Customers (
    Id              INT AUTO_INCREMENT PRIMARY KEY,
    Name            VARCHAR(150)  NOT NULL,
    Phone           VARCHAR(30)   NULL,
    Email           VARCHAR(150)  NULL,
    Address         TEXT          NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- Orders
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS Orders (
    Id              INT AUTO_INCREMENT PRIMARY KEY,
    CustomerId      INT           NULL,                    -- NULL = walk-in customer
    OrderDate       DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    TotalAmount     DECIMAL(18,2) NOT NULL DEFAULT 0
                    CHECK (TotalAmount >= 0),
    Status          VARCHAR(20)   NOT NULL DEFAULT 'Pending'
                    CHECK (Status IN ('Pending', 'Preparing', 'Completed', 'Cancelled')),
    Notes           TEXT          NULL,
    CONSTRAINT FK_Orders_Customers
        FOREIGN KEY (CustomerId) REFERENCES Customers (Id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- OrderItems: join table order <-> recipe
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS OrderItems (
    Id              INT AUTO_INCREMENT PRIMARY KEY,
    OrderId         INT           NOT NULL,
    RecipeId        INT           NOT NULL,
    Quantity        INT           NOT NULL DEFAULT 1
                    CHECK (Quantity > 0),
    UnitPrice       DECIMAL(18,2) NOT NULL DEFAULT 0
                    CHECK (UnitPrice >= 0),
    CONSTRAINT FK_OrderItems_Orders
        FOREIGN KEY (OrderId) REFERENCES Orders (Id),
    CONSTRAINT FK_OrderItems_Recipes
        FOREIGN KEY (RecipeId) REFERENCES Recipes (Id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- Purchases (ingredient purchases from suppliers)
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS Purchases (
    Id              INT AUTO_INCREMENT PRIMARY KEY,
    SupplierId      INT           NOT NULL,
    PurchaseDate    DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    TotalAmount     DECIMAL(18,2) NOT NULL DEFAULT 0
                    CHECK (TotalAmount >= 0),
    Status          VARCHAR(20)   NOT NULL DEFAULT 'Ordered'
                    CHECK (Status IN ('Ordered', 'Received', 'Cancelled')),
    Notes           TEXT          NULL,
    CONSTRAINT FK_Purchases_Suppliers
        FOREIGN KEY (SupplierId) REFERENCES Suppliers (Id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- PurchaseItems: join table purchase <-> ingredient
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS PurchaseItems (
    Id              INT AUTO_INCREMENT PRIMARY KEY,
    PurchaseId      INT           NOT NULL,
    IngredientId    INT           NOT NULL,
    Quantity        DECIMAL(18,2) NOT NULL
                    CHECK (Quantity > 0),
    UnitCost        DECIMAL(18,2) NOT NULL DEFAULT 0
                    CHECK (UnitCost >= 0),
    CONSTRAINT FK_PurchaseItems_Purchases
        FOREIGN KEY (PurchaseId) REFERENCES Purchases (Id),
    CONSTRAINT FK_PurchaseItems_Ingredients
        FOREIGN KEY (IngredientId) REFERENCES Ingredients (Id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ------------------------------------------------------------
-- Indexes for frequently queried foreign keys
-- ------------------------------------------------------------
CREATE INDEX IX_Ingredients_CategoryId         ON Ingredients (CategoryId);
CREATE INDEX IX_Inventories_IngredientId       ON Inventories (IngredientId);
CREATE INDEX IX_StockTransactions_IngredientId ON StockTransactions (IngredientId);
CREATE INDEX IX_StockTransactions_CreatedAt    ON StockTransactions (CreatedAt);
CREATE INDEX IX_Orders_CustomerId              ON Orders (CustomerId);
CREATE INDEX IX_Orders_Status                  ON Orders (Status);
CREATE INDEX IX_OrderItems_OrderId             ON OrderItems (OrderId);
CREATE INDEX IX_OrderItems_RecipeId            ON OrderItems (RecipeId);
CREATE INDEX IX_Purchases_SupplierId           ON Purchases (SupplierId);
CREATE INDEX IX_PurchaseItems_PurchaseId       ON PurchaseItems (PurchaseId);
CREATE INDEX IX_PurchaseItems_IngredientId     ON PurchaseItems (IngredientId);

SELECT 'All tables created successfully.' AS message;
