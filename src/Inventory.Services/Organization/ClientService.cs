using Inventory.Data.Repositories;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services.Organization;

public interface IClientService
{
    Task<PageResponse<ClientResponse>> ListAsync(string? search, bool? isEnabled, int page, int pageSize, CancellationToken cancellationToken);
    Task<ClientResponse?> FindAsync(int id, CancellationToken cancellationToken);
    Task<Result<ClientResponse>> CreateAsync(ClientRequest request, CancellationToken cancellationToken);
    Task<Result> UpdateAsync(int id, ClientRequest request, CancellationToken cancellationToken);
}

public sealed class ClientService(IClientRepository clients, AuditLog audit) : IClientService
{
    private const string Duplicate = "Ya existe un cliente con ese nombre";

    public Task<PageResponse<ClientResponse>> ListAsync(string? search, bool? isEnabled, int page, int pageSize, CancellationToken cancellationToken) =>
        clients.ListAsync(search, isEnabled, page, pageSize, cancellationToken);

    public Task<ClientResponse?> FindAsync(int id, CancellationToken cancellationToken) => clients.FindAsync(id, cancellationToken);

    public async Task<Result<ClientResponse>> CreateAsync(ClientRequest request, CancellationToken cancellationToken)
    {
        var client = new Client();
        Apply(client, request);
        try
        {
            await clients.AddAsync(client, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result<ClientResponse>.Fail(Result.Conflict(Duplicate));
        }
        await audit.WriteAsync("Client.Created", "Client", client.Id, $"Cliente {client.Name}", cancellationToken);
        return new ClientResponse(client.Id, client.Name, client.TaxId, client.Contact, client.IsEnabled);
    }

    public async Task<Result> UpdateAsync(int id, ClientRequest request, CancellationToken cancellationToken)
    {
        var client = await clients.GetForUpdateAsync(id, cancellationToken);
        if (client is null) return Result.NotFound("Cliente no encontrado");
        Apply(client, request);
        try
        {
            await clients.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result.Conflict(Duplicate);
        }
        await audit.WriteAsync("Client.Updated", "Client", id, $"Cliente {client.Name}, {(client.IsEnabled ? "habilitado" : "deshabilitado")}", cancellationToken);
        return Result.Ok();
    }

    private static void Apply(Client client, ClientRequest request)
    {
        client.Name = request.Name.Trim();
        client.TaxId = request.TaxId?.Trim() ?? string.Empty;
        client.Contact = request.Contact?.Trim() ?? string.Empty;
        client.IsEnabled = request.IsEnabled!.Value;
    }
}
