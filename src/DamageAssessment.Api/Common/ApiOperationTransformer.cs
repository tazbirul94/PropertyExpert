using DamageAssessment.Api.AssessmentRequests.Contracts;
using DamageAssessment.Api.AssessmentRequests;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace DamageAssessment.Api.Common;

/// <summary>
/// Completes each operation with what the generator cannot infer (Plan decision 13a): the hand-parsed request body, and the
/// <c>ETag</c> / <c>Location</c> headers of the responses that carry a request.
/// </summary>
internal sealed class ApiOperationTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var body = context.Description.ActionDescriptor.EndpointMetadata.OfType<DocumentedRequestBodyAttribute>().SingleOrDefault();
        if (body is not null)
        {
            operation.RequestBody = new OpenApiRequestBody
            {
                Required = true,
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/json"] = new() { Schema = new OpenApiSchemaReference(body.BodyType.Name, context.Document) },
                },
            };
        }

        foreach (var parameter in context.Description.ActionDescriptor.EndpointMetadata.OfType<DocumentedQueryParameterAttribute>())
        {
            operation.Parameters ??= [];
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = parameter.Name,
                In = ParameterLocation.Query,
                Required = false,
                Description = parameter.Description,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String },
            });
        }

        if (context.Description.ActionDescriptor.EndpointMetadata.OfType<RequiresIfMatchAttribute>().Any())
        {
            operation.Parameters ??= [];
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = "If-Match",
                In = ParameterLocation.Header,
                Required = true,
                Description = "The ETag of the request as last read, for example \"3\". Missing is 428, stale is 412.",
                Schema = new OpenApiSchema { Type = JsonSchemaType.String },
            });
        }

        var carriesRequest = context.Description.SupportedResponseTypes
            .Where(r => r.Type == typeof(AssessmentRequestResponse))
            .Select(r => r.StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .ToHashSet();
        foreach (var (status, response) in operation.Responses ?? [])
        {
            if (!carriesRequest.Contains(status) || response is not OpenApiResponse concrete)
            {
                continue;
            }

            concrete.Headers ??= new Dictionary<string, IOpenApiHeader>();
            concrete.Headers["ETag"] = Header("The version of the request as a quoted integer, to be sent back in If-Match.");
            if (status == "201")
            {
                concrete.Headers["Location"] = Header("The URL of the created request.");
            }
        }

        return Task.CompletedTask;
    }

    private static OpenApiHeader Header(string description) =>
        new() { Description = description, Schema = new OpenApiSchema { Type = JsonSchemaType.String } };
}
