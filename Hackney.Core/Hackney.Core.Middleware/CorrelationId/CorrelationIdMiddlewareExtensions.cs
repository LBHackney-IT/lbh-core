using System;
using Microsoft.AspNetCore.Builder;

namespace Hackney.Core.Middleware.CorrelationId
{
    public static class CorrelationIdMiddlewareExtensions
    {
        /// <summary>
        /// Adds the CorrelationId middleware to the MVC request pipeline
        /// </summary>
        /// <param name="builder">The application builder</param>
        /// <returns>The application builder</returns>
        public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            return builder.UseMiddleware<CorrelationIdMiddleware>();
        }
    }
}
