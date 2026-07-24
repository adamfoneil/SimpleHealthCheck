using Microsoft.AspNetCore.Http;

namespace SimpleHealthCheck;

internal sealed class HealthCheckRateLimitFilter(TimeSpan coolOffPeriod) : IEndpointFilter
{
    private readonly Lock _lock = new();
    private DateTimeOffset _lastServed = DateTimeOffset.MinValue;
    private byte[]? _cachedBody;
    private string? _cachedContentType;

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var now = DateTimeOffset.UtcNow;

        lock (_lock)
        {
            if (_cachedBody is not null && now - _lastServed < coolOffPeriod)
            {
                return new CachedHealthCheckResult(_cachedBody, _cachedContentType ?? "application/json", StatusCodes.Status429TooManyRequests);
            }
        }

        var httpContext = context.HttpContext;
        var originalBody = httpContext.Response.Body;

        using var buffer = new MemoryStream();
        httpContext.Response.Body = buffer;

        try
        {
            var result = await next(context);

            buffer.Seek(0, SeekOrigin.Begin);
            var body = buffer.ToArray();
            var contentType = httpContext.Response.ContentType;

            lock (_lock)
            {
                _lastServed = now;
                _cachedBody = body;
                _cachedContentType = contentType;
            }

            httpContext.Response.Body = originalBody;
            await originalBody.WriteAsync(body);

            return result;
        }
        catch
        {
            httpContext.Response.Body = originalBody;
            throw;
        }
    }

    private sealed class CachedHealthCheckResult(byte[] body, string contentType, int statusCode) : IResult
    {
        public async Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.StatusCode = statusCode;
            httpContext.Response.ContentType = contentType;
            await httpContext.Response.Body.WriteAsync(body);
        }
    }
}
