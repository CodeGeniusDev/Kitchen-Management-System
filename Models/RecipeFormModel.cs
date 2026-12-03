using System.ComponentModel.DataAnnotations;

namespace KitchenManagementSystem.Models;

/// <summary>Recipe header + ingredient lines (dynamic list, model-bound as Lines[i].X).</summary>
public class RecipeFormModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Recipe name is required.")]
    [StringLength(150, ErrorMessage = "Name is too long (max 150 characters).")]
    public string Name { get; set; } = string.Empty;

    [StringLength(2000, ErrorMessage = "Description is too long (max 2000 characters).")]
    public string? Description { get; set; }

    [Range(0, 100000, ErrorMessage = "Preparation time must be 0 or greater.")]
    public int PreparationTimeMinutes { get; set; }

    [Required(ErrorMessage = "Serving size is required.")]
    [Range(typeof(decimal), "0.01", "999999999", ErrorMessage = "Serving size must be greater than zero.")]
    public decimal ServingSize { get; set; } = 1m;

    [Range(typeof(decimal), "0", "999999999", ErrorMessage = "Selling price cannot be negative.")]
    public decimal SellingPrice { get; set; }

    public bool IsActive { get; set; } = true;

    public List<RecipeLineInput> Lines { get; set; } = new();
}

/// <summary>One ingredient line posted by the dynamic form.</summary>
public class RecipeLineInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Please select an ingredient.")]
    public int IngredientId { get; set; }

    [Range(typeof(decimal), "0.01", "999999999", ErrorMessage = "Quantity must be greater than zero.")]
    public decimal Quantity { get; set; }
}
