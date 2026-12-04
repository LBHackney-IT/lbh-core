using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hackney.Core.Middleware.Exception;

public static class ExceptionMiddlewareExtensions
{
    /// <summary>
    /// Adds a custom exception handler middleware to the MVC request pipeline, resolving
    /// an <see cref="ILogger"/> from the request's DI container.
    /// This handler will log the exception and then return a standard exception response to the caller.
    /// </summary>
    /// <param name="app">The application builder</param>
    /// <returns>The application builder</returns>
    public static IApplicationBuilder UseCustomExceptionHandler(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.UseExceptionHandler(appError =>
        {
            appError.Run(context =>
            {
                var logger = context.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger(typeof(ExceptionMiddlewareExtensions).FullName!);
                return HandleExceptions(context, logger);
            });
        });
    }

    /// <summary>
    /// Adds a custom exception handler middleware to the MVC request pipeline.
    /// This handler will log the exception and then return a standard exception response to the caller.
    /// </summary>
    /// <param name="app">The application builder</param>
    /// <param name="logger">The logger used to log unhandled exceptions</param>
    /// <returns>The application builder</returns>
    public static IApplicationBuilder UseCustomExceptionHandler(this IApplicationBuilder app, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(logger);

        return app.UseExceptionHandler(appError =>
        {
            appError.Run(context => HandleExceptions(context, logger));
        });
    }

    internal static async Task HandleExceptions(HttpContext context, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(logger);

        context.Response.ContentType = "application/json";
        string message = "Internal Server Error.";

        var contextFeature = context.Features.Get<IExceptionHandlerFeature>();
        if (contextFeature is not null)
        {
            if (contextFeature.Error is System.Exception ex)
                message = ex.Message;

            logger.LogError(contextFeature.Error, "Request failed.");
        }

        var correlationId = context.Request.Headers.GetHeaderValue(HeaderConstants.CorrelationId);
        var exceptionResult = new ExceptionResult(message, context.TraceIdentifier,
            correlationId, context.Response.StatusCode);
        await context.Response.WriteAsync(exceptionResult.ToString(), context.RequestAborted).ConfigureAwait(false);
    }
}
