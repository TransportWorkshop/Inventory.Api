using System.Linq.Expressions;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Data.Repositories;

public interface IClientRepository
{
    Task<PageResponse<ClientResponse>> ListAsync(string? search, bool? isEnabled, int page, int pageSize, CancellationToken cancellationToken);
    Task<ClientResponse?> FindAsync(int id, CancellationToken cancellationToken);
    Task<Client?> GetForUpdateAsync(int id, CancellationToken cancellationToken);
    Task<bool> IsEnabledAsync(int id, CancellationToken cancellationToken);
    Task AddAsync(Client client, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class ClientRepository(InventoryDbContext db) : IClientRepository
{
    private static readonly Expression<Func<Client, ClientResponse>> ToResponse = client =>
        new ClientResponse(client.Id, client.Name, client.TaxId, client.Contact, client.IsEnabled);

    public Task<PageResponse<ClientResponse>> ListAsync(string? search, bool? isEnabled, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Clients.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(client => client.Name.Contains(term) || client.TaxId.Contains(term));
        }
        if (isEnabled.HasValue) query = query.Where(client => client.IsEnabled == isEnabled.Value);
        return query.OrderBy(client => client.Name).ThenBy(client => client.Id).Select(ToResponse).ToPageAsync(page, pageSize, cancellationToken);
    }

    public Task<ClientResponse?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Clients.AsNoTracking().Where(client => client.Id == id).Select(ToResponse).SingleOrDefaultAsync(cancellationToken);

    public Task<Client?> GetForUpdateAsync(int id, CancellationToken cancellationToken) =>
        db.Clients.SingleOrDefaultAsync(client => client.Id == id, cancellationToken);

    public Task<bool> IsEnabledAsync(int id, CancellationToken cancellationToken) =>
        db.Clients.AnyAsync(client => client.Id == id && client.IsEnabled, cancellationToken);

    public async Task AddAsync(Client client, CancellationToken cancellationToken)
    {
        db.Clients.Add(client);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
