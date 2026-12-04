# Migration guide

## v1 → v2

### Target framework & dependencies

- **Target framework:** retarget consuming projects to `net10.0` (was `netstandard2.1`).
- **`Hackney.Core.JWT`:** bump to `>= 3.0.0` (fixes `MissingMethodException` from removed `ITokenFactory.Create(IHeaderDictionary, ...)`).
- **ASP.NET Core & JSON:** `Microsoft.AspNetCore.Diagnostics` `2.2.0` and transitive `Newtonsoft.Json` were removed in favour of `Microsoft.AspNetCore.App` and `System.Text.Json`. Add a direct `Newtonsoft.Json` reference if your app relied on it transitively.

### Breaking changes

- **`LoggingScopeMiddleware` scope key:** `UserEmail: {UserEmail}` is now `CallerIdentity: {CallerIdentity}` (logs `Email` for user tokens, `Id` for legacy machine tokens, or `ClientId` for Cognito M2M tokens, with `\r`/`\n` stripped). Update any log queries or alerts filtering on `UserEmail`.
- **`ExceptionMiddlewareExtensions.HandleExceptions`:** changed from `public` to `internal`. Use `app.UseCustomExceptionHandler()` instead.
- **`HttpHeadersExtensions.GetHeaderValue`:** empty or whitespace `key` now throws `ArgumentException` (was `ArgumentNullException` for `""`; `null` still throws `ArgumentNullException`). Return type is now annotated `string?`.
- **Nullability & argument validation:** NRT is enabled (`ExceptionResult.CorrelationId` and `GetHeaderValue` are nullable). Non-nullable public parameters now throw `ArgumentNullException` when passed `null`, including `RequestDelegate next` on `CorrelationIdMiddleware` and `LoggingScopeMiddleware`.

### Optional upgrades (non-breaking)

- **`UseCustomExceptionHandler()`:** a new parameterless overload resolves `ILogger` from DI — you can replace `app.UseCustomExceptionHandler(logger)` with `app.UseCustomExceptionHandler()`.
- **`CorrelationIdMiddleware`:** empty or whitespace `x-correlation-id` headers now generate a new GUID automatically.
