using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SimpleHealthCheck;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddSingleton(_ => new SqliteConnection(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddSimpleHealthChecks([
    ("Dummy", AlwaysSunny),
    ("Database", CheckMyDb)
]);

var app = builder.Build();

app.MapSimpleHealthCheck(TimeSpan.FromSeconds(5));

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.Run();

async Task<HealthCheckResult> CheckMyDb(IServiceProvider provider)
{
    var connection = provider.GetRequiredService<SqliteConnection>();
    await connection.OpenAsync();
    var command = connection.CreateCommand();
    command.CommandText = "SELECT 1";
    await command.ExecuteScalarAsync();
    return HealthCheckResult.Healthy("SQLite connection is healthy");
}

// this is just a fake health check to show that we can have multiple
async Task<HealthCheckResult> AlwaysSunny(IServiceProvider provider) => await Task.FromResult(HealthCheckResult.Healthy());
