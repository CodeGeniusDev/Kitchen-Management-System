namespace KitchenManagementSystem.Models;

/// <summary>
/// A customer order containing one or more order items
/// </summary>
public class Order
{
    public int Id { get; set; }
    public int? CustomerId { get; set; } // nullable: walk-in customers allowed
    public Customer? Customer { get; set; }
    public DateTime OrderDate { get; set; } = DateTime.UtcNow;
    public decimal TotalAmount { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public string? Notes { get; set; }

    // Navigation properties
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
}

public enum OrderStatus
{
    Pending,
    Preparing,
    Completed,
    Cancelled
}
