using DamageAssessment.Application;
using DamageAssessment.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddControllers();

var app = builder.Build();

app.MapControllers();

app.Run();

// Makes the entry point visible to WebApplicationFactory in IntegrationTests.
public partial class Program;
