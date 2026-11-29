namespace KitchenManagementSystem.Models;

/// <summary>
/// A single line item inside a purchase (one ingredient, quantity, cost)
/// </summary>
public class PurchaseItem
{
    public int Id { get; set; }
    public int PurchaseId { get; set; }
    public Purchase? Purchase { get; set; }
    public int IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
}
