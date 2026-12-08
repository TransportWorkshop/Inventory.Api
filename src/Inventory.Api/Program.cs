using System.Text.Json.Serialization;
using Inventory.Api;
using Inventory.Api.Auth;
using Inventory.Services;
using Inventory.Services.Accounts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.Options;

var initializeAdmin = args.Contains("--initialize-admin", StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(argument => argument != "--initialize-admin").ToArray());

var connectionString = builder.Configuration.GetConnectionString("Inventory");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Falta ConnectionStrings:Inventory. Configúrela con user-secrets o variables de entorno.");
}

builder.Services.AddControllers(options =>
    {
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
        options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
    })
    .AddJsonOptions(options =>
    {
        options.AllowInputFormatterExceptionMessages = false;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    })
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
        new BadRequestObjectResult(new ValidationProblemDetails(context.ModelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .ToDictionary(
                entry => entry.Key.TrimStart('$', '.'),
                entry => entry.Value!.Errors
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) || error.Exception is not null
                        ? "El valor enviado no es válido."
                        : error.ErrorMessage)
                    .ToArray()))
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Datos de entrada inválidos"
        }));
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
        "An error occurred while processing your request." => "Error interno del servidor",
        _ => context.ProblemDetails.Title
    };
});
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddInventoryServices(connectionString);
builder.Services.AddInventoryAuthentication(builder.Configuration);
builder.Services.AddInventoryRateLimits(builder.Configuration);
builder.Services.AddInventoryEmail();
if (builder.Configuration["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
{
    builder.Services.AddDataProtection()
        .SetApplicationName("Inventory.Api")
        .PersistKeysToFileSystem(new DirectoryInfo(Path.GetFullPath(keysPath, builder.Environment.ContentRootPath)));
}
builder.Services.AddOptions<BootstrapAdminOptions>().Bind(builder.Configuration.GetSection(BootstrapAdminOptions.SectionName)).ValidateDataAnnotations();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

if (initializeAdmin)
{
    Environment.ExitCode = await InitializeAdministratorAsync(app);
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseBranchContext();

app.MapOpenApi();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Inventory.Api"));
app.MapControllers();

app.Run();

static async Task<int> InitializeAdministratorAsync(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();
    BootstrapAdminOptions options;
    try
    {
        options = scope.ServiceProvider.GetRequiredService<IOptions<BootstrapAdminOptions>>().Value;
    }
    catch (OptionsValidationException)
    {
        app.Logger.LogError("BootstrapAdmin está incompleto o no es válido. Configure DisplayName, UserName, Email y Password con user-secrets o variables de entorno.");
        return 1;
    }

    var result = await scope.ServiceProvider.GetRequiredService<AdminInitializer>().InitializeAsync(options, CancellationToken.None);
    var (message, exitCode) = result switch
    {
        AdminInitializationResult.Created => ("Administrador creado.", 0),
        AdminInitializationResult.AdministratorExists => ("Ya existe un administrador; no se modificó ningún usuario.", 0),
        AdminInitializationResult.AccountConflict => ("El correo o nombre de usuario ya pertenece a otra cuenta; no se modificó ningún usuario.", 1),
        _ => ("Los datos del administrador no cumplen las reglas de seguridad; no se creó ningún usuario.", 1)
    };
    app.Logger.Log(exitCode == 0 ? LogLevel.Information : LogLevel.Error, "{Message}", message);
    return exitCode;
}

public partial class Program;
