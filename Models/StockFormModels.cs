using System.ComponentModel.DataAnnotations;

namespace KitchenManagementSystem.Models;

/// <summary>Stock In form - adds quantity, optionally updates unit cost.</summary>
public class StockInFormModel
{
    [Required(ErrorMessage = "Please select an ingredient.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select an ingredient.")]
    public int IngredientId { get; set; }

    [Required(ErrorMessage = "Quantity is required.")]
    [Range(typeof(decimal), "0.01", "999999999", ErrorMessage = "Quantity must be greater than zero.")]
    public decimal Quantity { get; set; }

    [Range(typeof(decimal), "0", "999999999", ErrorMessage = "Unit cost cannot be negative.")]
    public decimal? UnitCost { get; set; }

    [StringLength(100, ErrorMessage = "Reference is too long (max 100 characters).")]
    public string? Reference { get; set; }

    [StringLength(1000, ErrorMessage = "Notes are too long (max 1000 characters).")]
    public string? Notes { get; set; }
}

/// <summary>Stock Out form - removes quantity with a reason.</summary>
public class StockOutFormModel
{
    [Required(ErrorMessage = "Please select an ingredient.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select an ingredient.")]
    public int IngredientId { get; set; }

    [Required(ErrorMessage = "Quantity is required.")]
    [Range(typeof(decimal), "0.01", "999999999", ErrorMessage = "Quantity must be greater than zero.")]
    public decimal Quantity { get; set; }

    [Required(ErrorMessage = "A reason is required for stock out.")]
    [StringLength(500, ErrorMessage = "Reason is too long (max 500 characters).")]
    public string Reason { get; set; } = string.Empty;

    [StringLength(100, ErrorMessage = "Reference is too long (max 100 characters).")]
    public string? Reference { get; set; }
}

/// <summary>Stock Adjustment form - set absolute counted quantity.</summary>
public class StockAdjustFormModel
{
    [Required(ErrorMessage = "Please select an ingredient.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select an ingredient.")]
    public int IngredientId { get; set; }

    [Required(ErrorMessage = "Counted quantity is required.")]
    [Range(typeof(decimal), "0", "999999999", ErrorMessage = "Counted quantity cannot be negative.")]
    public decimal CountedQuantity { get; set; }

    [Required(ErrorMessage = "A reason is required for adjustments.")]
    [StringLength(500, ErrorMessage = "Reason is too long (max 500 characters).")]
    public string Reason { get; set; } = string.Empty;
}
