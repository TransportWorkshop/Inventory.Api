using Inventory.Data;
using Inventory.Data.Repositories;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services.Fleet;

public interface IVehicleService
{
    Task<PageResponse<VehicleResponse>> ListAsync(string? search, bool? isEnabled, int? clientId, int page, int pageSize, CancellationToken cancellationToken);
    Task<VehicleResponse?> FindAsync(int id, CancellationToken cancellationToken);
    Task<Result<VehicleResponse>> CreateAsync(VehicleRequest request, CancellationToken cancellationToken);
    Task<Result> UpdateAsync(int id, VehicleRequest request, CancellationToken cancellationToken);
}

public sealed class VehicleService(IVehicleRepository vehicles, IClientRepository clients, RequestContext context, AuditLog audit) : IVehicleService
{
    private const string Duplicate = "La patente ya existe";
    private const string InvalidClient = "El cliente no existe o está deshabilitado";

    public Task<PageResponse<VehicleResponse>> ListAsync(string? search, bool? isEnabled, int? clientId, int page, int pageSize, CancellationToken cancellationToken) =>
        vehicles.ListAsync(search, isEnabled, clientId, page, pageSize, cancellationToken);

    public Task<VehicleResponse?> FindAsync(int id, CancellationToken cancellationToken) => vehicles.FindAsync(id, cancellationToken);

    public async Task<Result<VehicleResponse>> CreateAsync(VehicleRequest request, CancellationToken cancellationToken)
    {
        if (context.BranchId is not { } branchId) return Result<VehicleResponse>.Fail(Result.Conflict("No tiene un local habilitado asignado"));
        if (request.ClientId is { } clientId && !await clients.IsEnabledAsync(clientId, cancellationToken))
        {
            return Result<VehicleResponse>.Fail(Result.Conflict(InvalidClient));
        }
        var vehicle = new Vehicle { BranchId = branchId };
        Apply(vehicle, request);
        try
        {
            await vehicles.AddAsync(vehicle, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result<VehicleResponse>.Fail(Result.Conflict(Duplicate));
        }
        var created = (await vehicles.FindAsync(vehicle.Id, cancellationToken))!;
        await audit.WriteAsync("Vehicle.Created", "Vehicle", vehicle.Id, Describe(created), cancellationToken);
        return created;
    }

    public async Task<Result> UpdateAsync(int id, VehicleRequest request, CancellationToken cancellationToken)
    {
        var vehicle = await vehicles.GetForUpdateAsync(id, cancellationToken);
        if (vehicle is null) return Result.NotFound("Vehículo no encontrado");
        if (request.ClientId is { } clientId && clientId != vehicle.ClientId && !await clients.IsEnabledAsync(clientId, cancellationToken))
        {
            return Result.Conflict(InvalidClient);
        }
        Apply(vehicle, request);
        try
        {
            await vehicles.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result.Conflict(Duplicate);
        }
        await audit.WriteAsync("Vehicle.Updated", "Vehicle", id, Describe((await vehicles.FindAsync(id, cancellationToken))!), cancellationToken);
        return Result.Ok();
    }

    private static string Describe(VehicleResponse vehicle) =>
        $"{vehicle.Plate}, interno {vehicle.InternalNumber}, {vehicle.Brand} {vehicle.Model}; {vehicle.ClientName ?? "flota propia"}; {(vehicle.IsEnabled ? "habilitado" : "deshabilitado")}";

    private static void Apply(Vehicle vehicle, VehicleRequest request)
    {
        vehicle.Plate = request.Plate.Trim().ToUpperInvariant();
        vehicle.InternalNumber = request.InternalNumber.Trim();
        vehicle.Brand = request.Brand.Trim();
        vehicle.Model = request.Model.Trim();
        vehicle.IsEnabled = request.IsEnabled!.Value;
        vehicle.ClientId = request.ClientId;
    }
}
