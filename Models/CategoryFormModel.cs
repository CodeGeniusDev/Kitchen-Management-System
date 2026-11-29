using System.ComponentModel.DataAnnotations;

namespace KitchenManagementSystem.Models;

/// <summary>Form model for category create/edit.</summary>
public class CategoryFormModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Category name is required.")]
    [StringLength(100, ErrorMessage = "Name cannot exceed 100 characters.")]
    [Display(Name = "Name")]
    public string Name { get; set; } = string.Empty;

    [StringLength(255, ErrorMessage = "Description cannot exceed 255 characters.")]
    [Display(Name = "Description")]
    public string? Description { get; set; }
}

/// <summary>Row model for the categories list (includes real ingredient count).</summary>
public class CategoryListItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int IngredientCount { get; set; }
}
