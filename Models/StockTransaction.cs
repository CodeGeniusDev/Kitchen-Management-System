namespace KitchenManagementSystem.Models;

/// <summary>
/// Every in/out movement of stock (purchase, sale, wastage, adjustment)
/// </summary>
public class StockTransaction
{
    public int Id { get; set; }
    public int IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }
    public TransactionType TransactionType { get; set; }
    public decimal Quantity { get; set; }
    public string? Reference { get; set; } // e.g. purchase or order number
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public enum TransactionType
{
    Purchase,   // stock in
    Sale,       // stock out
    Adjustment, // manual correction
    Wastage     // stock out (spoiled/damaged)
}
