namespace KitchenManagementSystem.Models;

/// <summary>
/// A dish/menu item made from ingredients
/// </summary>
public class Recipe
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int PreparationTimeMinutes { get; set; }
    public decimal ServingSize { get; set; }
    public decimal SellingPrice { get; set; }
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public ICollection<RecipeIngredient> RecipeIngredients { get; set; } = new List<RecipeIngredient>();
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
}
