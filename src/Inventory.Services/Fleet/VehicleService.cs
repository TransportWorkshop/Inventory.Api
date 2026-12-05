using Inventory.Data;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services.Fleet;

public interface IVehicleService
{
    Task<PageResponse<VehicleResponse>> ListAsync(string? search, bool? isEnabled, int page, int pageSize, CancellationToken cancellationToken);
    Task<VehicleResponse?> FindAsync(int id, CancellationToken cancellationToken);
    Task<Result<VehicleResponse>> CreateAsync(VehicleRequest request, CancellationToken cancellationToken);
    Task<Result> UpdateAsync(int id, VehicleRequest request, CancellationToken cancellationToken);
}

public sealed class VehicleService(InventoryDbContext db) : IVehicleService
{
    private const string Duplicate = "La patente ya existe";

    public Task<PageResponse<VehicleResponse>> ListAsync(string? search, bool? isEnabled, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Vehicles.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(vehicle => vehicle.Plate.Contains(term) || vehicle.InternalNumber.Contains(term)
                || vehicle.Brand.Contains(term) || vehicle.Model.Contains(term));
        }
        if (isEnabled.HasValue) query = query.Where(vehicle => vehicle.IsEnabled == isEnabled.Value);
        return query.OrderBy(vehicle => vehicle.Plate).Select(vehicle => ToResponse(vehicle)).ToPageAsync(page, pageSize, cancellationToken);
    }

    public Task<VehicleResponse?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Vehicles.AsNoTracking().Where(vehicle => vehicle.Id == id).Select(vehicle => ToResponse(vehicle)).SingleOrDefaultAsync(cancellationToken);

    public async Task<Result<VehicleResponse>> CreateAsync(VehicleRequest request, CancellationToken cancellationToken)
    {
        var vehicle = new Vehicle();
        Apply(vehicle, request);
        db.Vehicles.Add(vehicle);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return ToResponse(vehicle);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result<VehicleResponse>.Fail(Result.Conflict(Duplicate));
        }
    }

    public async Task<Result> UpdateAsync(int id, VehicleRequest request, CancellationToken cancellationToken)
    {
        var vehicle = await db.Vehicles.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (vehicle is null) return Result.NotFound("Vehículo no encontrado");
        Apply(vehicle, request);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Ok();
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result.Conflict(Duplicate);
        }
    }

    private static VehicleResponse ToResponse(Vehicle vehicle) =>
        new(vehicle.Id, vehicle.Plate, vehicle.InternalNumber, vehicle.Brand, vehicle.Model, vehicle.IsEnabled);

    private static void Apply(Vehicle vehicle, VehicleRequest request)
    {
        vehicle.Plate = request.Plate.Trim().ToUpperInvariant();
        vehicle.InternalNumber = request.InternalNumber.Trim();
        vehicle.Brand = request.Brand.Trim();
        vehicle.Model = request.Model.Trim();
        vehicle.IsEnabled = request.IsEnabled!.Value;
    }
}
