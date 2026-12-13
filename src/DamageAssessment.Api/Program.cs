using System.Text.Json.Serialization;
using DamageAssessment.Api.Common;
using DamageAssessment.Api.Notifications;
using DamageAssessment.Application;
using DamageAssessment.Application.Notifications;
using DamageAssessment.Infrastructure;
using DamageAssessment.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DamageAssessment")
    ?? throw new InvalidOperationException("Connection string 'DamageAssessment' is not configured.");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddApplication();
var deliveryPolicy = builder.Configuration.GetSection("Outbox").Get<DeliveryPolicy>() ?? new DeliveryPolicy();
builder.Services.AddInfrastructure(connectionString, deliveryPolicy);
if (builder.Configuration.GetValue("Outbox:WorkerEnabled", true))
{
    builder.Services.AddHostedService<OutboxWorker>();
}

// Enums travel by name (BL-20). MVC serializes the controller responses; the Http options feed the OpenAPI generator.
builder.Services.AddControllers(options =>
    {
        // Bodies are JSON read by hand (Plan decision 3). The default value providers would parse a form-encoded body before
        // the action runs and leave nothing to read, so only route and query values are provided.
        options.ValueProviderFactories.Clear();
        options.ValueProviderFactories.Add(new RouteValueProviderFactory());
        options.ValueProviderFactories.Add(new QueryStringValueProviderFactory());
    })
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDetailsCustomization.Apply);

// Every endpoint requires an API key unless it opts out; a new endpoint is protected by default (BL-06).
builder.Services.AddAuthentication(ApiKeyDefaults.Scheme).AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyDefaults.Scheme, null);
builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<ApiDocumentTransformer>();
    options.AddOperationTransformer<ApiOperationTransformer>();
});

var app = builder.Build();

await app.Services.MigrateDatabaseAsync();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();

// Swagger UI (decision 27) is static files that render the native OpenAPI document for manual testing, on only where
// configured (development, local compose). It sits before authentication because the fallback policy would answer 401 for
// its files; "Try it out" still sends the API key. The document itself stays the built-in one (MapOpenApi below).
if (app.Configuration.GetValue("Swagger:Enabled", false))
{
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Damage Assessment Intake API");
        options.RoutePrefix = "swagger";
    });
}
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapOpenApi().AllowAnonymous();

app.Run();

// Makes the entry point visible to WebApplicationFactory in IntegrationTests.
public partial class Program;
