# Hackney.Core.Middleware

ASP.NET Core middleware used by Hackney Web API services for correlation ids, request logging scope, exception responses, and request-body buffering.

Upgrading from v1? See the [migration guide](MIGRATION.md).

Middleware runs in the order it is registered in `Startup.Configure()` / the request pipeline. Register correlation before exception handling and logging scope when those features should share the same correlation id.

## Correlation middleware

Ensures every incoming request has an `x-correlation-id` header. If the header is missing, empty, or whitespace, a new GUID is generated and added to the request. The same value is written to the response headers when the response starts.

```csharp
using Hackney.Core.Middleware.CorrelationId;

namespace SomeApi
{
    public class Startup
    {
        public static void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            app.UseCorrelationId();
        }
    }
}
```

## Exception middleware

Registers a custom exception handler that logs the unhandled exception and returns a standard JSON error body:

```json
{
  "message": "String '2020-09-0 17:33:44' was not recognized as a valid DateTime.",
  "traceId": "0HM8BQ8L7EAEO:00000001",
  "correlationId": "3fbf8755-eb41-4c03-be9f-d0ccae470e39",
  "statusCode": 500
}
```

| Property      | Description                                        |
| :------------ | :------------------------------------------------- |
| message       | The message property from the unhandled exception. |
| traceId       | The trace id from the original HTTP request.       |
| correlationId | The correlation id for the request.                |
| statusCode    | The HTTP response status code.                     |

Register correlation middleware before this handler if error responses should include the correlation id.

```csharp
using Hackney.Core.Middleware.Exception;

namespace SomeApi
{
    public class Startup
    {
        public static void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            app.UseCustomExceptionHandler();
        }
    }
}
```

## Logging scope middleware

Opens a logging scope for each request that includes the correlation id (`CorrelationId`) and, when an `Authorization` JWT is present, the caller identity (`CallerIdentity`) decoded via `Hackney.Core.JWT` `ITokenFactory`:

- **User token:** `Email`
- **Legacy machine token:** `Id`
- **Cognito M2M token:** `ClientId`

Other log statements in that request then carry this data without repeating it. Newline characters (`\r`, `\n`) are stripped from both values before entering the logging scope.

Requires `ITokenFactory` to be registered (for example with `services.AddTokenFactory()` from `Hackney.Core.JWT`).

When used with correlation middleware, call `UseLoggingScope()` after `UseCorrelationId()`.

```csharp
using Hackney.Core.Middleware.Logging;

namespace SomeApi
{
    public class Startup
    {
        public static void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            app.UseCorrelationId();
            app.UseLoggingScope();
        }
    }
}
```

## Request body rewind

Enables buffering on the request body so later middleware or controllers can read it more than once. Required when using helpers such as `GetRawBodyStringAsync` from `Hackney.Core.Http`.

```csharp
using Hackney.Core.Middleware;

namespace SomeApi
{
    public class Startup
    {
        public static void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            app.EnableRequestBodyRewind();
        }
    }
}
```
