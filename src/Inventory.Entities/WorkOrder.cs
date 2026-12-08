namespace Inventory.Entities;

public sealed class WorkOrder
{
    public int Id { get; set; }
    public int VehicleId { get; set; }
    public Vehicle Vehicle { get; set; } = null!;
    public string Description { get; set; } = string.Empty;
    public WorkOrderStatus Status { get; set; } = WorkOrderStatus.Open;
    public Guid CreatedById { get; set; }
    public AppUser CreatedBy { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? StartedById { get; set; }
    public AppUser? StartedBy { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public Guid? ClosedById { get; set; }
    public AppUser? ClosedBy { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public int MovementCount { get; set; }
}

public enum WorkOrderStatus
{
    Open,
    InProgress,
    Closed
}
