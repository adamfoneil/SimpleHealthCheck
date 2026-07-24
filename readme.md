With this, I was looking for a very simple way to wire up health checks into ASP.NET Core web apps, in particular a database connectivity check. Because such endpoints are (typically) public and can be abused, I wanted to make it very easy to add rate limiting. I find the [rate limiting middelware](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0) overly complex to setup from scratch for this use case, so I wanted a simplified wrapper that accepts a `TimeSpan` cooling off period between calls.

You'd set this up in your app like this in Program.cs:

```csharp
builder.Services.AddSimpleHealthChecks([
   ("Database", CheckMyDatabaseAsync),
   ("SomethingElse", SomeOtherCheckAsync)
]);
```

Implement your health check methods like this. This is just an example using Sqlite, showing you can add logging within a failed check.

```csharp
async Task<HealthCheckResult> CheckMyDatabaseAsync(IServiceProvider provider)
{
    var logger = provider.GetRequiredService<ILogger<Program>>();

    try
    {
        var connection = provider.GetRequiredService<SqliteConnection>();
        await connection.OpenAsync();
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1";
        await command.ExecuteScalarAsync();
    
        return HealthCheckResult.Healthy("SQLite connection is healthy");
    }
    catch (Exception exc)
    {
        logger.LogError(exc, "Error in health check");
        return HealthCheckResult.Unhealthy("Oh no!!!!");
    }
}
```

Then in your mapping section, you map your health checks with with a `TimeSpan` argument to indicate how often you can call this with a 200 response. Calling any more often than this value returns the last cached response with a 429 (too many requests) status.

```csharp
app.MapSimpleHealthCheck(TimeSpan.FromSeconds(30));
```

NuGet package: [SimpleHealthChecks](https://www.nuget.org/packages/SimpleHealthChecks)