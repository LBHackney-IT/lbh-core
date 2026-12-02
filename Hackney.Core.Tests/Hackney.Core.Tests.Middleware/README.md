# Hackney.Core.Tests.Middleware

Unit tests for [Hackney.Core.Middleware](../../Hackney.Core/Hackney.Core.Middleware/README.md).

| Area | What it covers |
| --- | --- |
| `CorrelationId/CorrelationIdMiddlewareTests` | Adds a missing `x-correlation-id`, preserves an existing one, and writes it to the response. |
| `Exception/ExceptionMiddlewareTests` | `HandleExceptions` logging and the standard JSON error body. |
| `Exception/ExceptionResultTests` | Serialisation of `ExceptionResult`. |
| `Logging/LoggingScopeMiddlewareTests` | Logging scope contents (correlation id and user email) and that the next delegate runs. |
| `HttpHeadersExtensionsTests` | `GetHeaderValue` null/missing/empty/single/multi-value behaviour. |

## Gaps

These package surfaces are currently marked `[ExcludeFromCodeCoverage]` and still need tests:

- `BodyRewindMiddleware` / `EnableRequestBodyRewind`
- `UseCorrelationId`
- `UseCustomExceptionHandler`
- `UseLoggingScope`

## Run the tests

From the repository root:

```bash
dotnet test Hackney.Core.Tests/Hackney.Core.Tests.Middleware/Hackney.Core.Tests.Middleware.csproj
```

Or via Docker Compose:

```bash
docker compose build hackney-core-middleware-test
docker compose run hackney-core-middleware-test
```
