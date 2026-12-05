namespace Inventory.Entities;

public sealed class Vehicle
{
    public int Id { get; set; }
    public string Plate { get; set; } = string.Empty;
    public string InternalNumber { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
}
