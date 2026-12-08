namespace Inventory.Entities;

public sealed class Company
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
}

public sealed class Branch
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
}

public sealed class UserBranch
{
    public Guid UserId { get; set; }
    public int BranchId { get; set; }
}
