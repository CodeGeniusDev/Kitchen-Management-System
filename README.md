# Kitchen Management System

A small ASP.NET Core MVC and MySQL semester project for managing kitchen stock and orders.

## Stack

- ASP.NET Core MVC on .NET 10
- Entity Framework Core with Pomelo's MySQL provider
- MySQL 8.4
- Razor, Tailwind CSS 4, and plain JavaScript

## Features

- Cookie login with Admin, Manager, and Staff roles
- Categories, ingredients, suppliers, inventory, recipes, purchases, customers, and orders
- Inventory movements and order state changes handled by the application services
- A role-aware dashboard and read-only Inventory, Orders, and Purchases reports
- Profile and password management

Staff has read-only access and does not receive money values in the dashboard or Inventory report. Only Admin and Manager can open Orders and Purchases reports. User Management is Admin-only.

## Project structure

```text
Controllers/   MVC request handlers
Models/        EF entities, form models, and view models
Data/          KitchenDbContext
Services/      Business logic and data access
Views/         Razor pages and shared partials
Database/      MySQL schema, sample data, views, and app-user scripts
wwwroot/       Tailwind output, app CSS/JS, HTMX, jQuery validation, and Lucide
Program.cs     Dependency injection, authentication, and routing
```

## Database setup

Run these MySQL scripts in order:

1. `Database/01_CreateDatabase.sql`
2. `Database/02_CreateTables.sql`
3. `Database/03_InsertSampleData.sql`
4. `Database/04_CreateViews.sql`
5. Set the password in `Database/05_CreateAppUser.sql`, then run it.

Put the local connection string in `appsettings.Development.json` or .NET user-secrets. That file is ignored by Git. Keep real credentials out of `appsettings.json` and SQL scripts. The sample users have placeholder password hashes and cannot log in.

The SQL scripts define the schema. EF Core migrations are not used.

## Run

```bash
dotnet restore
npm install
npm run css:build
dotnet run
```

Open `/Account/Login`. In Development, `/Account/Setup` can create the first Admin if no active Admin exists.

## CSS

Tailwind CSS is built locally from `wwwroot/css/tailwind.input.css`; generated output is `wwwroot/css/tailwind.css`. Rebuild after changing Tailwind classes in Razor views:

```bash
npm run css:build
```

HTMX handles boosted internal navigation, URL history, content swaps, and request indicators. `wwwroot/js/site.js` handles shared navigation state, validation refresh after swaps, toasts, and modal interactions.
