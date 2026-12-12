using System.ComponentModel.DataAnnotations;

namespace KitchenManagementSystem.Models;

/// <summary>
/// ViewModel used by the Ingredient create/edit forms.
/// Keeps validation attributes separate from the database entity.
/// </summary>
public class IngredientFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ingredient name is required.")]
    [StringLength(150, ErrorMessage = "Name cannot exceed 150 characters.")]
    [Display(Name = "Ingredient Name")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a category.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a category.")]
    [Display(Name = "Category")]
    public int CategoryId { get; set; }

    [Required(ErrorMessage = "Unit is required (e.g. kg, liter, piece).")]
    [StringLength(20)]
    [Display(Name = "Unit")]
    public string Unit { get; set; } = string.Empty;

    [Required]
    [Range(0, 9999999.99, ErrorMessage = "Cost must be zero or greater.")]
    [Display(Name = "Cost per Unit")]
    public decimal CostPerUnit { get; set; }

    [Range(0, 9999999.99, ErrorMessage = "Reorder level must be zero or greater.")]
    [Display(Name = "Reorder Level")]
    public decimal ReorderLevel { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}
