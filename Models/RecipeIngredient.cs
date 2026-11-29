namespace KitchenManagementSystem.Models;

/// <summary>
/// Join table: which ingredients a recipe needs and how much
/// </summary>
public class RecipeIngredient
{
    public int Id { get; set; }
    public int RecipeId { get; set; }
    public Recipe? Recipe { get; set; }
    public int IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }
    public decimal Quantity { get; set; }
}
