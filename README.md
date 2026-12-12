# Kitchen Management System

A semester project for managing kitchen ingredients, stock, recipes, purchases, customers, and orders.

## Stack

- ASP.NET Core MVC targeting `net10.0` (.NET SDK 10.0.404 verified on the development machine)
- MySQL 8.4 and EF Core 9.0 with Pomelo 9.0.0
- MySqlConnector 2.6.2
- Tailwind CSS 4.3.5 (npm CLI); browser JavaScript is plain JavaScript

## Modules

- Dashboard: order totals, completed-order revenue for managers, recent orders, and low stock
- Categories, ingredients, suppliers, and inventory: catalogue, stock movements, adjustments, and history
- Recipes: recipe ingredients, selling prices, and estimated ingredient cost
- Purchases: ordered purchases and receiving into inventory
- Customers and orders: order status transitions and stock deduction/restoration
- Reports: inventory, orders, and purchases; reports are read-only
- Users and account settings: role management, profile, and password change

## Roles

| Module | Admin | Manager | Staff |
|---|---|---|---|
| Categories, ingredients, suppliers | Manage and view | Manage and view | View |
| Inventory and stock movements | Manage and view | Manage and view | View |
| Recipes | Manage and view | Manage and view | View |
| Purchases | Manage, receive, cancel, view | Manage, receive, cancel, view | View |
| Orders | Create, edit, transition, cancel, delete, view | Create, edit, transition, cancel, delete, view | Create, view, forward transitions only |
| Customers | Manage and view | Manage and view | View |
| Reports | All three reports | All three reports | Inventory report only |
| User management | Manage | No access | No access |
| Profile and password | Own account | Own account | Own account |

## Requirements

- .NET 10 SDK
- MySQL Server 8.4
- Node.js and npm
- A terminal (macOS Terminal or Windows PowerShell)

Install the .NET 10 SDK from Microsoft's .NET download page. On macOS, MySQL 8.4 and Node.js can be installed with Homebrew. On Windows, use the MySQL and Node.js installers. Ensure `dotnet`, `mysql`, `node`, and `npm` are available on `PATH`.

## Database setup

Create a fresh database by running these scripts in order from a MySQL administrator account:

1. `Database/01_CreateDatabase.sql`
2. `Database/02_CreateTables.sql`
3. `Database/03_InsertSampleData.sql`
4. `Database/04_CreateViews.sql`
5. `Database/05_CreateAppUser.sql`

Run them once against an empty database. Script 03 inserts demonstration records, including two users with the literal placeholder hash `REPLACE_WITH_HASH`; those records cannot sign in. Script 05 replaces the local `kitchen_app` account if it already exists. Choose a strong password in that script before running it, and keep the same value only in local configuration.

For a usable first administrator without seed users, run scripts 01, 02, 04, and 05, then start the app in Development and visit `/Account/Setup` before any active Admin exists. Setup is Development-only, forces the Admin role, and is disabled once an active Admin is present. If using script 03, prepare real password hashes in a local, untracked copy of its user seed rows; do not use plaintext passwords or commit the copy.

## Configure the connection

The committed `appsettings.json` contains a placeholder connection string. Keep real credentials outside tracked files.

On macOS or Windows, from the project root:

```sh
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=kitchen_management;User=kitchen_app;Password=YOUR_LOCAL_PASSWORD;"
```

Alternatively, set the environment variable `ConnectionStrings__DefaultConnection` for the process. `appsettings.Development.json` is ignored by Git and can hold local-only configuration. Use the `kitchen_app` account for the application, not the MySQL administrator account.

## Build and run

```sh
npm install
npm run css:build
dotnet build
dotnet run
```

Open the local URL printed by `dotnet run`. After adding or changing Tailwind classes in a view, run `npm run css:build` again.

## Troubleshooting

- **Port is in use:** stop the process using that port or start with `dotnet run --urls http://localhost:5090`.
- **MySQL connection fails:** check that MySQL is running, the database exists, the `kitchen_app` grant is present, and the local connection string is correct.
- **New view styles do not appear:** run `npm run css:build`, then reload the page.
- **Seed user cannot sign in:** `REPLACE_WITH_HASH` is intentionally not a password hash. Use a real local hash or create the first Admin through Development setup on a database with no active Admin.

## Two-person Git workflow

Keep `main` as the reviewed integration branch. Each student creates a short-lived branch from the agreed base, commits one coherent change, and opens a review before integration. Pull the latest base before starting new work, avoid editing the same files at the same time, and never commit local settings, database backups, or generated secrets.
