namespace KitchenManagementSystem.Models;

/// <summary>
/// A purchase of ingredients from a supplier
/// </summary>
public class Purchase
{
    public int Id { get; set; }
    public int SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public DateTime PurchaseDate { get; set; } = DateTime.UtcNow;
    public decimal TotalAmount { get; set; }
    public PurchaseStatus Status { get; set; } = PurchaseStatus.Ordered;
    public string? Notes { get; set; }

    // Navigation properties
    public ICollection<PurchaseItem> PurchaseItems { get; set; } = new List<PurchaseItem>();
}

public enum PurchaseStatus
{
    Ordered,
    Received,
    Cancelled
}
