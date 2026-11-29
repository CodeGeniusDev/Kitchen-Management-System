namespace KitchenManagementSystem.Models;

/// <summary>
/// Ingredient category (e.g. Vegetables, Dairy, Spices)
/// </summary>
public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    // Navigation (FK Ingredients.CategoryId already exists in the schema)
    public ICollection<Ingredient> Ingredients { get; set; } = new List<Ingredient>();
}
