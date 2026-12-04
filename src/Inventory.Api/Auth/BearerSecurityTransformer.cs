using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Inventory.Api.Auth;

public sealed class BearerSecurityTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Ingrese únicamente el token JWT obtenido en el login."
        };

        foreach (var description in context.DescriptionGroups.SelectMany(group => group.Items))
        {
            if (!description.ActionDescriptor.EndpointMetadata.OfType<IAuthorizeData>().Any()
                || description.RelativePath is null || description.HttpMethod is null)
            {
                continue;
            }

            var path = "/" + description.RelativePath;
            var method = new HttpMethod(description.HttpMethod);
            if (document.Paths.TryGetValue(path, out var item) && item.Operations?.TryGetValue(method, out var operation) == true)
            {
                operation.Security = [new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference("Bearer", document)] = []
                }];
                if (description.ActionDescriptor.EndpointMetadata.OfType<IAuthorizeData>().Any(data => data.Policy == "Administrator"))
                {
                    operation.Description = "Requiere un JWT válido y el rol Administrator.";
                }
            }
        }

        return Task.CompletedTask;
    }
}
