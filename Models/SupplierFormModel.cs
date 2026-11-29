using System.ComponentModel.DataAnnotations;

namespace KitchenManagementSystem.Models;

/// <summary>Form model for supplier create/edit (matches Suppliers schema).</summary>
public class SupplierFormModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Supplier name is required.")]
    [StringLength(150, ErrorMessage = "Name cannot exceed 150 characters.")]
    [Display(Name = "Name")]
    public string Name { get; set; } = string.Empty;

    [StringLength(100, ErrorMessage = "Contact person cannot exceed 100 characters.")]
    [Display(Name = "Contact Person")]
    public string? ContactPerson { get; set; }

    [StringLength(30, ErrorMessage = "Phone cannot exceed 30 characters.")]
    [RegularExpression(@"^[+()\-\s\d]{5,30}$", ErrorMessage = "Enter a valid phone number.")]
    [Display(Name = "Phone")]
    public string? Phone { get; set; }

    [StringLength(150, ErrorMessage = "Email cannot exceed 150 characters.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [Display(Name = "Email")]
    public string? Email { get; set; }

    [Display(Name = "Address")]
    public string? Address { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}
