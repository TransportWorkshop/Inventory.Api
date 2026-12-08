using System.Linq.Expressions;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Data.Repositories;

public interface IVehicleRepository
{
    Task<PageResponse<VehicleResponse>> ListAsync(string? search, bool? isEnabled, int? clientId, int page, int pageSize, CancellationToken cancellationToken);
    Task<VehicleResponse?> FindAsync(int id, CancellationToken cancellationToken);
    Task<Vehicle?> GetForUpdateAsync(int id, CancellationToken cancellationToken);
    Task<bool> IsEnabledAsync(int id, CancellationToken cancellationToken);
    Task AddAsync(Vehicle vehicle, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class VehicleRepository(InventoryDbContext db) : IVehicleRepository
{
    private static readonly Expression<Func<Vehicle, VehicleResponse>> ToResponse = vehicle =>
        new VehicleResponse(vehicle.Id, vehicle.Plate, vehicle.InternalNumber, vehicle.Brand, vehicle.Model, vehicle.IsEnabled,
            vehicle.ClientId, vehicle.Client == null ? null : vehicle.Client.Name);

    public Task<PageResponse<VehicleResponse>> ListAsync(string? search, bool? isEnabled, int? clientId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Vehicles.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(vehicle => vehicle.Plate.Contains(term) || vehicle.InternalNumber.Contains(term)
                || vehicle.Brand.Contains(term) || vehicle.Model.Contains(term));
        }
        if (isEnabled.HasValue) query = query.Where(vehicle => vehicle.IsEnabled == isEnabled.Value);
        if (clientId.HasValue) query = query.Where(vehicle => vehicle.ClientId == clientId.Value);
        return query.OrderBy(vehicle => vehicle.Plate).Select(ToResponse).ToPageAsync(page, pageSize, cancellationToken);
    }

    public Task<VehicleResponse?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Vehicles.AsNoTracking().Where(vehicle => vehicle.Id == id).Select(ToResponse).SingleOrDefaultAsync(cancellationToken);

    public Task<Vehicle?> GetForUpdateAsync(int id, CancellationToken cancellationToken) =>
        db.Vehicles.SingleOrDefaultAsync(vehicle => vehicle.Id == id, cancellationToken);

    public Task<bool> IsEnabledAsync(int id, CancellationToken cancellationToken) =>
        db.Vehicles.AnyAsync(vehicle => vehicle.Id == id && vehicle.IsEnabled, cancellationToken);

    public async Task AddAsync(Vehicle vehicle, CancellationToken cancellationToken)
    {
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
