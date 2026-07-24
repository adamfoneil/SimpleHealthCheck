using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using System.Text.Json;

namespace SimpleHealthCheck;

public static class StartupExtensions
{
    public static void AddSimpleHealthChecks(this IServiceCollection services, (string Name, Func<IServiceProvider, Task<HealthCheckResult>> Method)[] checks)
    {
        var builder = services.AddHealthChecks();

        foreach (var (name, method) in checks)
        {
            builder.Add(new HealthCheckRegistration(
                name: name,
                factory: sp => new DelegateHealthCheck(sp, method),
                failureStatus: null,
                tags: null));
        }
    }

    public static void MapSimpleHealthCheck(this IEndpointRouteBuilder routeBuilder, TimeSpan coolOffPeriod, string? route = null)
    {        
        route ??= "/api/health";

        routeBuilder.MapHealthChecks(route, new()
        {
            ResultStatusCodes = AlwaysSuccess(),
            ResponseWriter = WriteJsonResponse
        }).NotMoreThan(coolOffPeriod);
    }

    private static Dictionary<HealthStatus, int> AlwaysSuccess() => new()
    {
        [HealthStatus.Degraded] = 200,
        [HealthStatus.Healthy] = 200,
        [HealthStatus.Unhealthy] = 200
    };

    /// <summary>
    /// causes caller to get 429 error (too many requests) when called more often than specified duration
    /// </summary>
    public static IEndpointConventionBuilder NotMoreThan(this IEndpointConventionBuilder conventionBuilder, TimeSpan duration) =>
        conventionBuilder.AddEndpointFilter(new HealthCheckRateLimitFilter(duration));

    private sealed class DelegateHealthCheck(IServiceProvider sp, Func<IServiceProvider, Task<HealthCheckResult>> method) : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
            => method(sp);
    }

    private static Task WriteJsonResponse(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";

        var result = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = e.Value.Duration
            })
        };

        return context.Response.WriteAsJsonAsync(result, JsonSerializerOptions.Web);
    }
}
