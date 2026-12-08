namespace Inventory.Entities;

public sealed class Client
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TaxId { get; set; } = string.Empty;
    public string Contact { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
}
