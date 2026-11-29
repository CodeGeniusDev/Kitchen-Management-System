namespace KitchenManagementSystem.Models;

/// <summary>
/// Current stock level of an ingredient (one row per ingredient/location)
/// </summary>
public class Inventory
{
    public int Id { get; set; }
    public int IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }
    public decimal QuantityInStock { get; set; }
    public string? Location { get; set; } // e.g. "Main Store", "Kitchen"
    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
}
