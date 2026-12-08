namespace Inventory.Entities;

public sealed class Part
{
    public int Id { get; set; }
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public string Unit { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public int MinimumStock { get; set; }
    public int Stock { get; set; }
    public bool IsEnabled { get; set; } = true;
}
