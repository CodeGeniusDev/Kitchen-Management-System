using System.ComponentModel.DataAnnotations;

namespace KitchenManagementSystem.Models;

/// <summary>Purchase header + item lines (dynamic list, model-bound as Lines[i].X).</summary>
public class PurchaseFormModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Please select a supplier.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a supplier.")]
    public int SupplierId { get; set; }

    [Required(ErrorMessage = "Purchase date is required.")]
    public DateTime PurchaseDate { get; set; } = DateTime.Today;

    [StringLength(1000, ErrorMessage = "Notes are too long (max 1000 characters).")]
    public string? Notes { get; set; }

    public List<PurchaseLineInput> Lines { get; set; } = new();
}

/// <summary>One item line posted by the dynamic form.</summary>
public class PurchaseLineInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Please select an ingredient.")]
    public int IngredientId { get; set; }

    [Range(typeof(decimal), "0.01", "999999999", ErrorMessage = "Quantity must be greater than zero.")]
    public decimal Quantity { get; set; }

    [Range(typeof(decimal), "0", "999999999", ErrorMessage = "Unit cost cannot be negative.")]
    public decimal UnitCost { get; set; }
}
