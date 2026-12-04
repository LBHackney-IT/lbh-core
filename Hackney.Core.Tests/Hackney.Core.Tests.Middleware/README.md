# Hackney.Core.Tests.Middleware

Unit tests for [Hackney.Core.Middleware](../../Hackney.Core/Hackney.Core.Middleware/README.md).

| Area | What it covers |
| --- | --- |
| `BodyRewindTests` | `BodyRewindMiddleware` request-body buffering and `EnableRequestBodyRewind` registration / null guard. |
| `CorrelationId/CorrelationIdMiddlewareTests` | Adds a missing or blank/whitespace `x-correlation-id`, preserves an existing request/response header, writes it to the response, and registers via `UseCorrelationId`. |
| `Exception/ExceptionMiddlewareTests` | `UseCustomExceptionHandler` (both DI-resolved and explicit-logger overloads) pipeline registration and `HandleExceptions` logging and standard JSON error body. |
| `Exception/ExceptionResultTests` | Construction, null guards, and `System.Text.Json` serialisation of `ExceptionResult`. |
| `Logging/LoggingScopeMiddlewareTests` | Logging scope contents (`CorrelationId` and `CallerIdentity` for User, Legacy Machine, and Cognito M2M tokens), newline sanitisation, next delegate invocation, and registration via `UseLoggingScope`. |
| `HttpHeadersExtensionsTests` | `GetHeaderValue` null/empty/whitespace key validation, missing/null/empty/single/multi-value behaviour. |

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
