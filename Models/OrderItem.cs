namespace KitchenManagementSystem.Models;

/// <summary>
/// A single line item inside an order (one recipe, a quantity)
/// </summary>
public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order? Order { get; set; }
    public int RecipeId { get; set; }
    public Recipe? Recipe { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
