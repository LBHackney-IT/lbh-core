# Hackney.Core.Credentials.Abstractions

This package defines how a credential is described, without saying where it is stored. It's needed to take advantage of `DelegatingHandler` middleware approach when setting up `HttpClient`s for a given application such that each consuming class would get its own isolated HTTP pipeline and credentials.

This solution is abstracted and generalised because our Hackney applications don't have a standard way of securing APIs, meaning, both API keys and a couple of kinds of bearer tokens need to be supported. To add further complexity, there's no standard way the applications would retrieve these credentials. As such, the classes in this package create an abstracted interface that unifies how these credentials ought to be configured within the application.

Reason why it's a standalone package is that it gives the flexibility to define custom `ICredentialProvider` implementations while keeping the consumers decoupled from `Hackney.Core.ParametersAndSecrets`, which needs to implement its own members of this interface. Meaning, the consumers of this package can create their own credential providers without being forced to pull in AWS Parameters Store & Secrets Manager specific assemblies, as well as various custom class implementations when all they needs is to configure a non-AWS-stored credentials.

## Core concepts

The package separates **how a credential is retrieved** from **how an `HttpClient` asks for it** using three types:

| Type                  | Purpose                                                                                                 |
| :-------------------- | :------------------------------------------------------------------------------------------------------ |
| `ICredentialProvider` | Exposes `GetValueAsync(key, ct)` to fetch the raw secret value from a backing store.                    |
| `CredentialReference` | Pairs a lookup key with instructions on how to register and resolve its `ICredentialProvider` from DI.  |
| `CredentialFrom`      | The entry point applications use when configuring an `HttpClient` to specify which credential it needs. |

Out of the box, `CredentialFrom` provides `Custom(...)` for app-specific sources, and this package extends it with two built-in local sources: `EnvironmentVariable(...)` and `Configuration(...)` factory methods. Shared infrastructure packages extend `CredentialFrom` using the same mechanism—for example, `Hackney.Core.ParametersAndSecrets` adds `CredentialFrom.SecretsManager(...)` and `CredentialFrom.ParameterStore(...)`.

## Built-in credential sources

Because reading credentials from environment variables or `IConfiguration` is common across services, both providers are included in this package so teams don't have to reimplement them.

- **`CredentialFrom.EnvironmentVariable(name)`:** Reads directly from process environment variables via a single shared provider instance (no DI registration needed). Best for Lambda functions or containers where secrets are always injected as raw environment variables.
- **`CredentialFrom.Configuration(key)`:** Resolves keys from `IConfiguration` (supporting `appsettings.json`, `dotnet user-secrets`, environment variables, nested `:` section syntax, and in-memory test overrides). Registers `ConfigurationCredentialProvider` as a singleton with `TryAdd`, so an existing registration wins.

Both providers fail fast with an `InvalidOperationException` if the requested key is missing, empty, or whitespace, preventing misconfigured deployments from sending blank authentication headers.

```csharp
// Read directly from a process environment variable
services.AddApiKeyClient<IVendorGateway, VendorGateway>(
    vendorUri,
    CredentialFrom.EnvironmentVariable("VENDOR_API_KEY"));

// Read from IConfiguration (appsettings, user secrets, env vars, or test overrides)
services.AddLegacyTokenClient<ITenureApiGateway, TenureApiGateway>(
    tenureUri,
    CredentialFrom.Configuration("Services:Tenure:ApiToken"));
```

## Using a custom credential source

If your application reads credentials from a store not covered by the built-in sources or a shared package (such as mounted secret files or a third-party vault), implement `ICredentialProvider` and reference it with `CredentialFrom.Custom`.

### 1. Implement `ICredentialProvider`

Keep two rules in mind when writing a provider:

- **Async and self-caching:** `GetValueAsync` is asynchronous so providers can query network-bound stores without blocking threads. Any remote provider is responsible for caching its own values.
- **Thread-safe and key-agnostic:** A single `ICredentialProvider` instance is typically shared across multiple `DelegatingHandler` pipelines, each passing its own `key` concurrently. Do not bind a single, specific key or secret to a provider instance field. Always look up and cache values keyed by the `key` argument (for example, using a `ConcurrentDictionary`).

```csharp
// Example: a provider that relies on an injected client from DI
public sealed class SecretVaultCredentialProvider(IVaultClient vaultClient) : ICredentialProvider
{
    public async Task<string> GetValueAsync(string key, CancellationToken ct = default)
    {
        var secret = await vaultClient.ReadSecretAsync(key, ct);

        return string.IsNullOrWhiteSpace(secret)
            ? throw new InvalidOperationException($"Vault secret '{key}' is not set or is empty.")
            : secret;
    }
}
```

- **DI-managed (`CredentialFrom.Custom<TProvider>(key)`):** Use this when your provider takes constructor dependencies (such as `IVaultClient` or `ILogger`). It registers `TProvider` as a singleton using `TryAdd`, meaning if you register your own instance earlier in startup, the earlier one wins.
- **Instance-based (`CredentialFrom.Custom(key, instance)`):** Use this for simple providers with no DI dependencies where passing a pre-built instance is cleaner. Reuse one instance across clients that read from the same store—because `Custom` uses the provider's type name as `Source`, avoid creating multiple instances of the same provider type backed by different locations that share key names.

```csharp
// Option A: Let DI instantiate the provider so it receives IVaultClient
services.AddLegacyTokenClient<ITenureApiGateway, TenureApiGateway>(
    tenureUri,
    CredentialFrom.Custom<SecretVaultCredentialProvider>("secret/tenure-api/token"));

// Option B: Pass a pre-built instance for dependency-free providers.
// Note: `secretsDirectory` configures where the store reads from (not a specific key),
// so this single instance stays key-agnostic and is reused across multiple clients.
var secretFiles = new MountedSecretFileProvider(secretsDirectory: "/run/secrets");

services.AddApiKeyClient<IVendorGateway, VendorGateway>(
    vendorUri,
    CredentialFrom.Custom("vendor-api-key", secretFiles));

services.AddApiKeyClient<IBillingGateway, BillingGateway>(
    billingUri,
    CredentialFrom.Custom("billing-api-key", secretFiles));
```

**Caveat to the above:** `CredentialFrom.Custom` uses the provider's type name as `Source`. Avoid creating separate instances of the same provider type pointing to different locations with overlapping key names (such as `"/run/secrets/team-a"` and `"/run/secrets/team-b"` both requesting `"api-key"`), because they produce identical `(Source, Key)` pairs and will collide in composite caches. Instead, share one root instance with prefixed keys or create a `CredentialReference` directly with a distinct `Source` per location:

```csharp
// Fix 1: Share one root instance and differentiate keys by path
var secretFiles = new MountedSecretFileProvider(secretsDirectory: "/run/secrets");

services.AddApiKeyClient<IProductAGateway, ProductAGateway>(
    productAUri,
    CredentialFrom.Custom("product-a/api-key", secretFiles));

services.AddApiKeyClient<IProductBGateway, ProductBGateway>(
    productBUri,
    CredentialFrom.Custom("product-b/api-key", secretFiles));

// Fix 2: Or construct CredentialReference directly with a distinct Source per location
var productAFiles = new MountedSecretFileProvider(secretsDirectory: "/run/secrets/product-a");
var productBFiles = new MountedSecretFileProvider(secretsDirectory: "/run/secrets/product-b");

services.AddApiKeyClient<IProductAGateway, ProductAGateway>(
    productAUri,
    new CredentialReference(
        Source: "MountedSecretFile:product-a",
        Key: "api-key",
        Register: static _ => { },
        Resolve: _ => productAFiles));

services.AddApiKeyClient<IProductBGateway, ProductBGateway>(
    productBUri,
    new CredentialReference(
        Source: "MountedSecretFile:product-b",
        Key: "api-key",
        Register: static _ => { },
        Resolve: _ => productBFiles));
```

## Exposing a new `CredentialFrom` source in a shared library

If multiple applications share a custom secret store (for example, HashiCorp Vault), create a shared library that extends `CredentialFrom` using a C# 14 static extension block in `namespace Hackney.Core.Credentials`. This gives consuming apps the same discoverable syntax as the built-in providers and `Hackney.Core.ParametersAndSecrets` without forcing them to wire up `CredentialFrom.Custom<...>()` repeatedly.

```csharp
namespace Hackney.Core.Credentials;

public static class VaultCredentialFrom
{
    extension(CredentialFrom)
    {
        public static CredentialReference Vault(string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);

            return new CredentialReference(
                Source: "Vault",
                Key: path,
                Register: static services => services.TryAddSingleton<VaultCredentialProvider>(),
                Resolve: static sp => sp.GetRequiredService<VaultCredentialProvider>());
        }
    }
}

// Consuming applications can now write:
CredentialFrom.Vault("secret/data/my-api/key");
```

- **Keep `Register` and `Resolve` `static`:** Marking both lambdas `static` enforces at compile time that they cannot capture `path` or short-lived local objects—preventing a single client's key from being baked into a shared singleton or a disposed dependency from crashing later when `IHttpClientFactory` lazily invokes `Resolve`.
- **Use a distinct `Source` name per store:** `Source` and `Key` are combined to form composite cache keys (such as the Cognito token cache key). Reusing a `Source` name across different stores can cause cache collisions if two stores happen to share a key name.

## Requirements & dependencies

- **.NET 10 SDK (C# 14):** Required because both the built-in providers and external packages extend `CredentialFrom` using C# 14 static `extension` members.
- **`Microsoft.Extensions.DependencyInjection.Abstractions`:** Needed by `CredentialReference.Register` so each credential source can self-register its provider with `IServiceCollection` during `HttpClient` setup.
- **`Microsoft.Extensions.Configuration.Abstractions`:** Needed by the built-in `ConfigurationCredentialProvider` to read from `IConfiguration`.

Both Microsoft packages are lightweight abstractions already included in every ASP.NET Core application, so they add no practical dependency overhead.
