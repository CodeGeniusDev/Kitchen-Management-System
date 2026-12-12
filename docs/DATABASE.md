# Database

This reference was checked against `Database/02_CreateTables.sql` and the live `kitchen_management` schema on 2026-12-12 using SELECTs and EF reverse engineering into `/tmp`. The live database had 13 base tables and three views. No database objects or rows were changed during the inspection.

## Tables

| Table | Purpose and columns | Primary key | Foreign keys |
|---|---|---|---|
| `Users` | Login identity and role: `Id`, `FullName`, `Username`, `Email`, `PasswordHash`, `Role`, `IsActive`, `CreatedAt` | `Id` | — |
| `Categories` | Ingredient groups: `Id`, `Name`, `Description` | `Id` | — |
| `Suppliers` | Ingredient suppliers: `Id`, `Name`, `ContactPerson`, `Phone`, `Email`, `Address`, `IsActive` | `Id` | — |
| `Ingredients` | Ingredient catalogue: `Id`, `Name`, `CategoryId`, `Unit`, `CostPerUnit`, `ReorderLevel`, `IsActive` | `Id` | `CategoryId → Categories.Id` |
| `Inventories` | On-hand quantity by ingredient/location: `Id`, `IngredientId`, `QuantityInStock`, `Location`, `LastUpdated` | `Id` | `IngredientId → Ingredients.Id` |
| `StockTransactions` | Stock movement ledger: `Id`, `IngredientId`, `TransactionType`, `Quantity`, `Reference`, `Notes`, `CreatedAt` | `Id` | `IngredientId → Ingredients.Id` |
| `Recipes` | Menu items: `Id`, `Name`, `Description`, `PreparationTimeMinutes`, `ServingSize`, `SellingPrice`, `IsActive` | `Id` | — |
| `RecipeIngredients` | Ingredients and quantities in each recipe: `Id`, `RecipeId`, `IngredientId`, `Quantity` | `Id` | `RecipeId → Recipes.Id`; `IngredientId → Ingredients.Id` |
| `Customers` | Customer contact details: `Id`, `Name`, `Phone`, `Email`, `Address` | `Id` | — |
| `Orders` | Order header: `Id`, `CustomerId`, `OrderDate`, `TotalAmount`, `Status`, `Notes` | `Id` | nullable `CustomerId → Customers.Id` |
| `OrderItems` | Recipe and price snapshot per order line: `Id`, `OrderId`, `RecipeId`, `Quantity`, `UnitPrice` | `Id` | `OrderId → Orders.Id`; `RecipeId → Recipes.Id` |
| `Purchases` | Purchase header: `Id`, `SupplierId`, `PurchaseDate`, `TotalAmount`, `Status`, `Notes` | `Id` | `SupplierId → Suppliers.Id` |
| `PurchaseItems` | Ingredient and cost per purchase line: `Id`, `PurchaseId`, `IngredientId`, `Quantity`, `UnitCost` | `Id` | `PurchaseId → Purchases.Id`; `IngredientId → Ingredients.Id` |

All foreign keys use the database's default `NO ACTION`/restrict behavior. The live schema has unique indexes on `Users.Username`, `Users.Email`, `Categories.Name`, and `(RecipeId, IngredientId)` in `RecipeIngredients`. Supporting indexes exist for ingredient/category, inventory/ingredient, stock transaction ingredient/date, order/customer/status, order item order/recipe, purchase/supplier, and purchase item purchase/ingredient lookups.

## Database CHECK constraints

The live MySQL 8.4 schema enforces these constraints:

- `Users.Role`: Admin, Manager, or Staff.
- `Ingredients.CostPerUnit` and `ReorderLevel` are non-negative.
- `Inventories.QuantityInStock` is non-negative.
- `StockTransactions.TransactionType` is Purchase, Sale, Adjustment, or Wastage; `Quantity > 0`.
- `Recipes.PreparationTimeMinutes >= 0`, `ServingSize > 0`, and `SellingPrice >= 0`.
- `RecipeIngredients.Quantity > 0`.
- `Orders.TotalAmount >= 0`; status is Pending, Preparing, Completed, or Cancelled.
- `OrderItems.Quantity > 0` and `UnitPrice >= 0`.
- `Purchases.TotalAmount >= 0`; status is Ordered, Received, or Cancelled.
- `PurchaseItems.Quantity > 0` and `UnitCost >= 0`.

The SQL scripts and live MySQL contain these CHECK constraints. The hand-written `KitchenDbContext` does not declare them as EF model metadata, and Pomelo's scaffold output did not emit them either. MySQL remains the enforcing layer.

## Views

| View | Result |
|---|---|
| `vw_LowStockIngredients` | Active ingredients whose stock is at or below reorder level |
| `vw_OrderSummary` | Orders with customer name, stored total, and item count |
| `vw_RecipeCost` | Active recipe selling price, estimated ingredient cost, and estimated profit |

The app does not query these views. Dashboard, inventory, and report data are queried through services from the base tables.

## Entity relationship diagram

```mermaid
erDiagram
    Users {
        int Id PK
        string Username UK
        string Email UK
        string Role
    }
    Categories {
        int Id PK
        string Name UK
    }
    Suppliers {
        int Id PK
        string Name
    }
    Ingredients {
        int Id PK
        int CategoryId FK
        decimal CostPerUnit
        decimal ReorderLevel
    }
    Inventories {
        int Id PK
        int IngredientId FK
        decimal QuantityInStock
    }
    StockTransactions {
        int Id PK
        int IngredientId FK
        string TransactionType
        decimal Quantity
    }
    Recipes {
        int Id PK
        decimal SellingPrice
    }
    RecipeIngredients {
        int Id PK
        int RecipeId FK
        int IngredientId FK
        decimal Quantity
    }
    Customers {
        int Id PK
    }
    Orders {
        int Id PK
        int CustomerId FK
        string Status
    }
    OrderItems {
        int Id PK
        int OrderId FK
        int RecipeId FK
        decimal UnitPrice
    }
    Purchases {
        int Id PK
        int SupplierId FK
        string Status
    }
    PurchaseItems {
        int Id PK
        int PurchaseId FK
        int IngredientId FK
        decimal UnitCost
    }

    Categories ||--o{ Ingredients : groups
    Ingredients ||--o{ Inventories : stocked_as
    Ingredients ||--o{ StockTransactions : moved_by
    Recipes ||--o{ RecipeIngredients : uses
    Ingredients ||--o{ RecipeIngredients : included_in
    Customers o|--o{ Orders : places
    Orders ||--o{ OrderItems : contains
    Recipes ||--o{ OrderItems : sold_as
    Suppliers ||--o{ Purchases : supplies
    Purchases ||--o{ PurchaseItems : contains
    Ingredients ||--o{ PurchaseItems : purchased_as
```

## Live schema and scaffold comparison

The successful verification used `dotnet-ef` 9.0.0 and Pomelo 9.0.0 from a disposable project in `/tmp`, targeting MySQL Server 8.4.13. No generated entity or context file was copied into this project. The generated model contained all 13 tables and all three views. The hand-written entities have the same 13 table names, scalar column names, CLR value types, nullability, primary keys, and navigation relationships. Its four enum properties use string conversions for the corresponding VARCHAR columns; scaffold output represents those values as strings.

The following metadata differences remain:

| Area | Live/scaffold result | Hand-written model |
|---|---|---|
| Views | Three view types were scaffolded | No view DbSets; no service queries the views |
| String facets | Scaffold includes VARCHAR lengths and TEXT column types | Those lengths/types are not explicitly configured |
| Defaults | Scaffold records server defaults, including timestamps, active flags, status, and numeric defaults | Most server defaults are not configured; entity initializers supply values for normal app writes |
| Indexes | Unique user/category/recipe-line indexes and all supporting indexes are present | Several indexes are not configured; the recipe-line composite index is configured without `IsUnique` |
| CHECK constraints | Present in SQL/live MySQL, not emitted in scaffold model | Not declared in EF metadata |
| FK delete behavior | Database reports NO ACTION; scaffold maps non-cascading behavior | EF conventions can model cascade behavior for required relationships |
| Collation | Live tables use `utf8mb4_0900_ai_ci` | The context does not set table collation; `01_CreateDatabase.sql` requests `utf8mb4_unicode_ci` |

Column shape and normal query materialization align, but the EF metadata is not an exact schema description. Do not describe the entities as scaffold-generated. Since the app has no migration/startup schema path and services enforce the current workflows, this phase keeps the handwritten model to avoid changing delete/default behavior. A scaffold-based replacement should be planned separately with explicit metadata/validation classes and CRUD regression tests.

## Optional cleanup script

`Database/08_CleanupData.sql` is an optional, separate cleanup for an existing
demo database. It is not part of the fresh setup sequence. It previews exact
rows, wraps writes in a transaction, deactivates test users, removes
unambiguously test-only orders/purchases/supplier/ledger rows, corrects
Purchase 1's header from its lines, and adds one clearly labelled opening
balance adjustment per mismatching ingredient.

The script uses the app's existing `ADJ:+` / `ADJ:-` convention and keeps
stored inventory quantities as the demo truth. It contains a final
verification block and is safe to re-run because it recalculates mismatches
before adding adjustments. Take a fresh backup before running it.

## Current live-data findings

The live database was inspected with SELECT-only queries on 2026-12-12. The
following findings are current at that inspection time:

- Users `admin` and `manager` have placeholder password hashes and cannot
  authenticate. Active test users `staff1`, `manager2`, and `testx` are
  present. The active real Admin `abdullah` is kept by the cleanup.
- Cancelled test orders 3, 4, and 5 have notes `test order A`,
  `walk-in test`, and `edited order`.
- Received test purchases 3 and 5 have notes `concurrency test purchase` and
  `edit test updated`.
- Supplier 4 is named `demo` and is not referenced by a purchase.
- No test-named customer or ingredient was present.
- Stock transaction IDs 62 and 63 use `Reference = CSV-INJ-TEST`.
- Purchase 1 stores `TotalAmount = 5,400.00`, while its five lines total
  `18,500.00`.
- All 13 ingredients currently differ from the net stock transaction ledger.
  After removing test-only order/purchase/CSV rows, all 13 still differ.
  The cleanup adds one opening-balance adjustment per ingredient.

The live database had 6 users, 7 categories, 13 ingredients, 13 inventory
rows, 63 stock transactions, 4 recipes, 5 orders, 4 purchases, 2 customers,
and 3 suppliers at the time of inspection.
