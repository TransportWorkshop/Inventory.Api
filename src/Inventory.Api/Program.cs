using System.Threading.RateLimiting;
using Inventory.Api;
using Inventory.Api.Auth;
using Inventory.Api.Roles;
using Inventory.Api.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

var initializeAdmin = args.Contains("--initialize-admin", StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(argument => argument != "--initialize-admin").ToArray());

builder.Services.AddControllers(options => options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider()))
    .ConfigureApiBehaviorOptions(options =>
{
    options.InvalidModelStateResponseFactory = context => new BadRequestObjectResult(new ValidationProblemDetails(
        context.ModelState.Where(entry => entry.Value?.Errors.Count > 0)
            .ToDictionary(entry => entry.Key, entry => new[] { "El valor enviado no es válido o es obligatorio." }))
    {
        Status = StatusCodes.Status400BadRequest,
        Title = "Datos de entrada inválidos"
    });
});
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecurityTransformer>());
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    context.ProblemDetails.Title = context.ProblemDetails.Title switch
    {
        "Bad Request" => "Solicitud inválida",
        "Unauthorized" => "Autenticación requerida",
        "Forbidden" => "No tiene permisos para realizar esta acción",
        "Not Found" => "Recurso no encontrado",
        "Method Not Allowed" => "Método HTTP no permitido",
        "Unsupported Media Type" => "Tipo de contenido no admitido",
        "Too Many Requests" => "Demasiados intentos. Intente nuevamente más tarde",
        "Internal Server Error" => "Error interno del servidor",
        _ => context.ProblemDetails.Title
    };
});
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddInventoryAuth(builder.Configuration);
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<RoleService>();
builder.Services.AddHostedService<MongoInitializationService>();
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>()
            .WriteAsync(new ProblemDetailsContext
            {
                HttpContext = context.HttpContext,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Demasiados intentos. Intente nuevamente más tarde"
                }
            });
    };
});

builder.Services
    .AddOptions<MongoOptions>()
    .Bind(builder.Configuration.GetSection(MongoOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(MongoOptions.IsValidConnectionString, "Mongo:ConnectionString no es una cadena MongoDB válida. Revise user-secrets o las variables de entorno.")
    .Validate(MongoOptions.IsValidDatabaseName, "Mongo:DatabaseName no es un nombre de base válido.")
    .ValidateOnStart();

builder.Services.AddSingleton<IMongoClient>(services =>
{
    var options = services.GetRequiredService<IOptions<MongoOptions>>().Value;
    var settings = MongoClientSettings.FromConnectionString(options.ConnectionString);
    settings.ServerSelectionTimeout = TimeSpan.FromSeconds(5);
    return new MongoClient(settings);
});

builder.Services.AddSingleton(services =>
{
    var options = services.GetRequiredService<IOptions<MongoOptions>>().Value;
    return services.GetRequiredService<IMongoClient>().GetDatabase(options.DatabaseName);
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

if (initializeAdmin)
{
    try
    {
        using var scope = app.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<AdminInitializer>().InitializeAsync(CancellationToken.None);
        if (result == AdminInitializationResult.DuplicateUserName)
        {
            app.Logger.LogError("El nombre de usuario ya existe; no se creó ni modificó ningún usuario");
            Environment.ExitCode = 1;
        }
        else
        {
            app.Logger.LogInformation("{Result}", result == AdminInitializationResult.Created ? "Administrador creado" : "El correo ya existe; no se modificó ningún usuario");
            Environment.ExitCode = 0;
        }
    }
    catch (Exception exception) when (exception is MongoException or TimeoutException)
    {
        app.Logger.LogError("No se pudo acceder a MongoDB. Revise la conexión, los permisos y el índice de correo.");
        Environment.ExitCode = 1;
    }
    finally
    {
        await app.DisposeAsync();
    }
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRouting();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Inventory.Api"));
app.MapControllers();

app.Run();

public partial class Program;
