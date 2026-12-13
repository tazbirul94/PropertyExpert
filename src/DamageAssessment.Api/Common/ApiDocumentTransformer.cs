using DamageAssessment.Api.AssessmentRequests.Contracts;
using DamageAssessment.Api.AssessmentRequests;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace DamageAssessment.Api.Common;

/// <summary>
/// Completes the generated OpenAPI document with what the generator cannot see (Plan decision 13a): the API-key
/// scheme, the hand-parsed request bodies and the problem-details shape. Enum values come from the Domain enums
/// through the schema generator, so the allowed values cannot drift from the code.
/// </summary>
internal sealed class ApiDocumentTransformer : IOpenApiDocumentTransformer
{
    private static readonly Type[] DocumentedSchemas =
        [typeof(CreateAssessmentRequestBody), typeof(AddDocumentsBody), typeof(TransitionBody), typeof(HistoryEntryResponse), typeof(ApiProblemDetails)];

    public async Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info.Title = "Damage Assessment Intake API";
        document.Info.Version = "v1";
        document.Servers = []; // the host is whatever the caller used; the generated "0.0.0.0" entry is misleading

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            [ApiKeyDefaults.Scheme] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Name = ApiKeyDefaults.HeaderName,
                Description = "API key of the calling corporation. Every /api endpoint requires it; /health and this document do not.",
            },
        };
        document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(ApiKeyDefaults.Scheme, document)] = [] }];

        document.Components.Schemas ??= new Dictionary<string, IOpenApiSchema>();
        foreach (var type in DocumentedSchemas)
        {
            document.Components.Schemas[type.Name] = await context.GetOrCreateSchemaAsync(type, null, cancellationToken);
        }
    }
}
