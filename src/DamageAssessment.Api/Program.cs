using DamageAssessment.Application;
using DamageAssessment.Infrastructure;
using DamageAssessment.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DamageAssessment")
    ?? throw new InvalidOperationException("Connection string 'DamageAssessment' is not configured.");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString);
builder.Services.AddControllers();

var app = builder.Build();

await app.Services.MigrateDatabaseAsync();

app.MapControllers();

app.Run();

// Makes the entry point visible to WebApplicationFactory in IntegrationTests.
public partial class Program;
