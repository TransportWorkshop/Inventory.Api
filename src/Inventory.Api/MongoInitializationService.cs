using Inventory.Api.Auth;
using MongoDB.Driver;

namespace Inventory.Api;

public sealed class MongoInitializationService(IUserStore users, ILogger<MongoInitializationService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await users.EnsureInitializedAsync(stoppingToken);
                logger.LogInformation("Colecciones, índices y roles básicos preparados");
                return;
            }
            catch (Exception exception) when (exception is MongoException or TimeoutException)
            {
                logger.LogWarning("No se pudo preparar MongoDB. Revise la conexión, los permisos, los índices y los roles básicos; se volverá a intentar.");
            }

            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }
}
