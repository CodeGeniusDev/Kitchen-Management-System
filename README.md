# Kitchen Management System

A web-based Kitchen Management System built as a university project.
It manages ingredients, inventory, suppliers, recipes, customers, orders and purchases.

## Technologies Used

| Layer      | Technology                                              |
|------------|---------------------------------------------------------|
| Frontend   | HTML5, CSS3, JavaScript, Bootstrap 5, Tailwind CSS 4, Razor (.cshtml) |
| Backend    | ASP.NET Core MVC, C#, .NET 10                            |
| ORM        | Entity Framework Core 9 (Pomelo.EntityFrameworkCore.MySql) |
| Database   | MySQL 8.4                                               |

## Project Folder Structure

```
KitchenManagementSystem/
├── Controllers/          # MVC controllers (HomeController for now)
├── Models/               # EF Core entity classes + enums
├── Data/                 # KitchenDbContext (EF Core DbContext)
├── Services/             # Business logic services (added later per module)
├── Views/                # Razor views
│   ├── Home/             # Dashboard (Index) + /Home/DbCheck health check
│   └── Shared/           # _Layout.cshtml (sidebar + topbar + footer)
├── Database/             # SQL scripts (see "Database Scripts" below)
│   └── archive/          # Old SQL Server drafts - NOT used
├── tailwind.config.js    # Tailwind content scan paths
├── package.json          # CSS build scripts only (no JS framework)
├── wwwroot/
│   ├── css/site.css        # App layout + theme styles
│   ├── css/tailwind.input.css  # Tailwind source (preflight disabled)
│   ├── css/tailwind.css    # Compiled Tailwind output (generated)
│   ├── js/site.js          # Shared client-side script (sidebar toggle)
│   ├── images/             # Static images
│   └── lib/                # Bootstrap, jQuery (bundled by template)
├── Program.cs            # App startup, DI, routing
├── appsettings.json      # Configuration (placeholders only - no secrets)
├── appsettings.Development.json  # LOCAL secrets - gitignored, do not commit
└── KitchenManagementSystem.csproj
```

## Database Scripts (execution order)

All scripts are **MySQL 8.4** and safe to re-run (`IF NOT EXISTS` / `DROP VIEW IF EXISTS`).

| Order | File                        | Purpose                                        |
|-------|-----------------------------|------------------------------------------------|
| 1     | `01_CreateDatabase.sql`     | Creates `kitchen_management` database          |
| 2     | `02_CreateTables.sql`       | 13 tables with PKs, FKs, CHECK constraints, indexes |
| 3     | `03_InsertSampleData.sql`   | Sample data inside ONE transaction             |
| 4     | `04_CreateViews.sql`        | Helper views (low stock, order summary, recipe cost) |
| 5     | `05_CreateAppUser.sql`      | Dedicated least-privilege app DB user          |

> `Database/archive/SQLQuery1-5.sql` are old **SQL Server (T-SQL)** drafts kept for
> reference only - they cannot run on MySQL and are not part of the schema.

### Run the scripts

```bash
cd KitchenManagementSystem/Database
mysql -u root < 01_CreateDatabase.sql
mysql -u root < 02_CreateTables.sql
mysql -u root < 03_InsertSampleData.sql
mysql -u root < 04_CreateViews.sql
# Edit 05_CreateAppUser.sql password first, then:
mysql -u root < 05_CreateAppUser.sql
```

## Database Schema

**Tables (13):** `Users`, `Categories`, `Suppliers`, `Ingredients`, `Inventories`,
`StockTransactions`, `Recipes`, `RecipeIngredients`, `Customers`, `Orders`,
`OrderItems`, `Purchases`, `PurchaseItems`.

**Key design decisions:**
- All tables use `InnoDB` + `utf8mb4`; money/quantity columns are `DECIMAL(18,2)`.
- Enum-like columns (`Role`, `Status`, `TransactionType`) are `VARCHAR` with `CHECK`
  constraints listing allowed values.
- `Inventories.QuantityInStock >= 0` prevents negative stock; all quantities/prices
  have `CHECK` constraints.
- `Orders.CustomerId` is nullable → walk-in customers allowed.
- `RecipeIngredients` and join tables (`OrderItems`, `PurchaseItems`) link many-to-many
  relationships with their own surrogate PKs.
- Indexes on all foreign keys + `Orders.Status`, `StockTransactions.CreatedAt`.

**Views (3):** `vw_LowStockIngredients`, `vw_OrderSummary`, `vw_RecipeCost`.

EF Core models in `Models/` mirror the tables. Enums are stored as strings via
`HasConversion<string>()`. The SQL scripts are the **source of truth** for the
schema - EF Core migrations are intentionally NOT used (no `Migrations/` folder,
no `Database.Migrate()` call) so nothing overwrites the SQL-defined schema.

## Configure MySQL

1. Create the database user (script `05_CreateAppUser.sql`) and note the password.
2. Put the **real** connection string in `appsettings.Development.json`
   (this file is gitignored):

   ```json
   "ConnectionStrings": {
     "DefaultConnection": "Server=localhost;Port=3306;Database=kitchen_management;User=kitchen_app;Password=YOUR_PASSWORD;"
   }
   ```

3. `appsettings.json` keeps placeholders only - **never commit real credentials**.
   Alternatives: .NET user-secrets (`dotnet user-secrets set "ConnectionStrings:DefaultConnection" "..."`).

## Run the Project

```bash
cd KitchenManagementSystem
dotnet restore
dotnet run
```

Dashboard: `/` — Database health check: `/Home/DbCheck` (temporary, dev only).

## Tailwind CSS

Tailwind CSS v4 is compiled locally (no CDN). Bootstrap and Tailwind coexist —
Tailwind's preflight/reset is disabled so it won't fight Bootstrap's styles.

```bash
npm install          # once, after cloning
npm run css:build    # compile once
npm run css:watch    # recompile automatically while editing .cshtml files
```

Only classes found in `Views/**/*.cshtml` (and `wwwroot/js`) are generated.
**Important:** after adding a new view or new Tailwind classes, run
`npm run css:build` (or keep `npm run css:watch` running during development).
If pages render unstyled, the compiled CSS is stale - rebuild it.

## Security Notes

- Dedicated DB user `kitchen_app`@`localhost` with only `SELECT, INSERT, UPDATE, DELETE`
  on `kitchen_management.*` - no root account, no DDL rights.
- Passwords/connection strings live only in `appsettings.Development.json` (gitignored)
  or user-secrets; `appsettings.json` has placeholders.
- EF Core uses parameterized queries - never concatenate user input into SQL.
- `/Home/DbCheck` is Admin-only and returns generic status only; real exception details stay in logs.
- Passwords are hashed with ASP.NET Core `PasswordHasher` (PBKDF2). Sample users
  in `03_InsertSampleData.sql` have `REPLACE_WITH_HASH` placeholders and cannot log in.

## Authentication & Users

Cookie auth (HttpOnly, SameSite=Lax, sliding 8h). Login: `/Account/Login`.
First admin: visit `/Account/Setup` in Development (disabled once an admin exists).
Roles: Admin (everything), Manager (view + manage Ingredients), Staff (read-only).
User management: `/Users` (Admin only). Deactivated users cannot log in.
