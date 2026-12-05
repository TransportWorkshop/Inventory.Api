namespace Inventory.Entities;

public sealed class StockMovement
{
    public int Id { get; set; }
    public int PartId { get; set; }
    public Part Part { get; set; } = null!;
    public MovementType Type { get; set; }
    public int Quantity { get; set; }
    public int StockAfter { get; set; }
    public string Reason { get; set; } = string.Empty;
    public int? WorkOrderId { get; set; }
    public WorkOrder? WorkOrder { get; set; }
    public int? ReversesId { get; set; }
    public StockMovement? Reverses { get; set; }
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
}

public enum MovementType
{
    Entry,
    Exit,
    Adjustment,
    Reversal
}
