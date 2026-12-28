using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using ReziHub.Api.Infrastructure.Auth;

namespace ReziHub.Api.Infrastructure.OpenApi;

/// <summary>
/// Configures OpenAPI document metadata, defines the X-Api-Key security scheme,
/// and applies it only to endpoints decorated with [Authorize].
/// </summary>
public sealed class ApiKeySecurityTransformer : IOpenApiDocumentTransformer, IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        document.Info = new OpenApiInfo
        {
            Title = "ReziHub API",
            Version = "v1",
            Description = "REST API for Romanian residency exam results (2023–2025), featuring keyset pagination, F# scoring analytics, and repartiție spot allocations."
        };

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[ApiKeyAuthenticationHandler.SchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Header,
            Name = ApiKeyAuthenticationHandler.HeaderName,
            Description = "API key authentication via the X-Api-Key header (validated against SHA-256 hashes stored in PostgreSQL)."
        };

        return Task.CompletedTask;
    }

    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        var requiresAuth = metadata.OfType<IAuthorizeData>().Any();
        var allowsAnonymous = metadata.OfType<IAllowAnonymous>().Any();

        if (!requiresAuth || allowsAnonymous)
        {
            return Task.CompletedTask;
        }

        var schemeReference = new OpenApiSecuritySchemeReference(
            ApiKeyAuthenticationHandler.SchemeName,
            context.Document);

        operation.Security ??= [];
        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [schemeReference] = []
        });

        return Task.CompletedTask;
    }
}
