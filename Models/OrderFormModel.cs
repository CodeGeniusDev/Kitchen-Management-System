using System.ComponentModel.DataAnnotations;

namespace KitchenManagementSystem.Models;

/// <summary>Order header + recipe lines. Prices are NEVER posted - the server
/// snapshots each recipe's SellingPrice into OrderItems.UnitPrice.</summary>
public class OrderFormModel
{
    public int Id { get; set; }

    /// <summary>0 / null = walk-in customer.</summary>
    [Display(Name = "Customer")]
    public int? CustomerId { get; set; }

    [Required(ErrorMessage = "Order date is required.")]
    [Display(Name = "Order Date")]
    public DateTime OrderDate { get; set; } = DateTime.Now;

    [StringLength(1000, ErrorMessage = "Notes are too long (max 1000 characters).")]
    public string? Notes { get; set; }

    public List<OrderLineInput> Lines { get; set; } = new();
}

public class OrderLineInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Please select a recipe.")]
    public int RecipeId { get; set; }

    [Range(1, 1000, ErrorMessage = "Quantity must be between 1 and 1000.")]
    public int Quantity { get; set; } = 1;
}
