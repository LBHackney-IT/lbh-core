using Hackney.Core.JWT;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace Hackney.Core.Middleware.Logging;

public class LoggingScopeMiddleware
{
    private readonly RequestDelegate _next;

    public LoggingScopeMiddleware(RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(next);
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ITokenFactory tokenFactory, ILogger<LoggingScopeMiddleware> logger)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(tokenFactory);
        ArgumentNullException.ThrowIfNull(logger);

        var correlationId = context.Request.Headers.GetHeaderValue(HeaderConstants.CorrelationId);
        var authorizationHeader = context.Request.Headers.GetHeaderValue(HeaderNames.Authorization)?.Trim();
        var callerIdentity = ResolveCallerIdentity(tokenFactory, authorizationHeader);

        using var _ = logger.BeginScope(
            "CorrelationId: {CorrelationId}; CallerIdentity: {CallerIdentity}",
            SanitizeForLog(correlationId),
            SanitizeForLog(callerIdentity));

        await _next(context).ConfigureAwait(false);
    }

    private static string? SanitizeForLog(string? value) =>
        value?.Replace("\r", string.Empty, StringComparison.Ordinal)
             .Replace("\n", string.Empty, StringComparison.Ordinal);

    private static string? ResolveCallerIdentity(ITokenFactory tokenFactory, string? authorizationHeader)
    {
        if (string.IsNullOrWhiteSpace(authorizationHeader))
            return null;

        return tokenFactory.IdentifyHackneyToken(authorizationHeader) switch
        {
            HackneyTokenType.User => tokenFactory.DecodeStandardToken(authorizationHeader)?.Email,
            HackneyTokenType.MachineLegacy => tokenFactory.Decode<LegacyMachineToken>(authorizationHeader)?.Id,
            HackneyTokenType.CognitoM2M => tokenFactory.DecodeCognitoM2MToken(authorizationHeader)?.ClientId,
            _ => null
        };
    }
}

public static class LoggingScopeMiddlewareExtensions
{
    /// <summary>
    /// Adds the LoggingScope middleware to the MVC request pipeline
    /// </summary>
    /// <param name="builder">The application builder</param>
    /// <returns>The application builder</returns>
    public static IApplicationBuilder UseLoggingScope(this IApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.UseMiddleware<LoggingScopeMiddleware>();
    }
}
