namespace Inventory.Data;

public sealed class RequestContext
{
    public Guid? UserId { get; set; }
    public int? BranchId { get; set; }
}
