using KitchenManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace KitchenManagementSystem.Data;

/// <summary>
/// EF Core database context for the Kitchen Management System.
/// Table/column names match the SQL scripts in the Database folder.
/// </summary>
public class KitchenDbContext : DbContext
{
    public KitchenDbContext(DbContextOptions<KitchenDbContext> options)
        : base(options)
    {
    }

    // DbSets - one for each table
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<Inventory> Inventories => Set<Inventory>();
    public DbSet<StockTransaction> StockTransactions => Set<StockTransaction>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppSetting>().HasKey(a => a.SettingKey);

        // Enums are stored as strings for readability in the database
        modelBuilder.Entity<User>()
            .Property(u => u.Role)
            .HasConversion<string>();

        modelBuilder.Entity<StockTransaction>()
            .Property(t => t.TransactionType)
            .HasConversion<string>();

        modelBuilder.Entity<Order>()
            .Property(o => o.Status)
            .HasConversion<string>();

        modelBuilder.Entity<Purchase>()
            .Property(p => p.Status)
            .HasConversion<string>();

        // Decimal precision for money/quantity columns
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(decimal) || property.ClrType == typeof(decimal?))
                {
                    property.SetPrecision(18);
                    property.SetScale(2);
                }
            }
        }

        // Indexes for commonly queried foreign keys
        modelBuilder.Entity<Ingredient>()
            .HasIndex(i => i.CategoryId);

        modelBuilder.Entity<Inventory>()
            .HasIndex(i => i.IngredientId);

        modelBuilder.Entity<StockTransaction>()
            .HasIndex(t => t.IngredientId);

        modelBuilder.Entity<RecipeIngredient>()
            .HasIndex(r => new { r.RecipeId, r.IngredientId });

        modelBuilder.Entity<OrderItem>()
            .HasIndex(o => o.OrderId);

        modelBuilder.Entity<PurchaseItem>()
            .HasIndex(p => p.PurchaseId);
    }
}
