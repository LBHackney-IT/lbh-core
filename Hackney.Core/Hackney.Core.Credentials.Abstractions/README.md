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

Out of the box, `CredentialFrom.Custom(...)` is built in for app-specific sources. Shared infrastructure packages extend `CredentialFrom` with their own factory methods—for example, `Hackney.Core.ParametersAndSecrets` adds `CredentialFrom.SecretsManager(...)` and `CredentialFrom.ParameterStore(...)`.

## Using a custom credential source

If your application reads credentials from a source not covered by a shared package (such as `IConfiguration` or environment variables), implement `ICredentialProvider` and reference it with `CredentialFrom.Custom`.

### 1. Implement `ICredentialProvider`

`GetValueAsync` is asynchronous so providers can support network-bound secret stores without blocking threads. If your provider fetches values over the network, it is responsible for caching them internally.

```csharp
// Reads from IConfiguration so both appsettings.json and environment variables work
public sealed class ConfigurationCredentialProvider(IConfiguration configuration) : ICredentialProvider
{
    public Task<string> GetValueAsync(string key, CancellationToken ct = default) =>
        Task.FromResult(
            configuration[key]
            ?? throw new InvalidOperationException($"Configuration value '{key}' is not set."));
}
```

### 2. Wire it up with `CredentialFrom.Custom`

Choose between the two `Custom` overloads depending on whether your provider needs services from Dependency Injection:

- **DI-managed (`CredentialFrom.Custom<TProvider>(key)`):** Use this when your provider takes constructor dependencies (such as `IConfiguration` or `ILogger`). It registers `TProvider` as a singleton using `TryAdd`, meaning if you register your own instance earlier in startup, the earlier one wins.
- **Instance-based (`CredentialFrom.Custom(key, instance)`):** Use this for simple, stateless providers with no constructor dependencies where DI instantiation isn't needed.

```csharp
// Option A: Let DI instantiate the provider so it receives IConfiguration
services.AddLegacyTokenClient<ITenureApiGateway, TenureApiGateway>(
    tenureUri,
    CredentialFrom.Custom<ConfigurationCredentialProvider>("TenureApiToken"));

// Option B: Pass a pre-built instance for dependency-free providers
services.AddApiKeyClient<IVendorGateway, VendorGateway>(
    vendorUri,
    CredentialFrom.Custom("VENDOR_API_KEY", new EnvVarCredentialProvider()));
```

## Exposing a new `CredentialFrom` source in a shared library

If multiple applications share a custom secret store (for example, HashiCorp Vault), create a shared library that extends `CredentialFrom` using a C# 14 static extension block. This gives consuming apps the same discoverable syntax as `Hackney.Core.ParametersAndSecrets` without forcing them to wire up `CredentialFrom.Custom<...>()` repeatedly.

```csharp
namespace Hackney.Core.Credentials;

public static class VaultCredentialFrom
{
    extension(CredentialFrom)
    {
        public static CredentialReference Vault(string path) => new(
            Source: "Vault",
            Key: path,
            Register: services => services.TryAddSingleton<VaultCredentialProvider>(),
            Resolve: sp => sp.GetRequiredService<VaultCredentialProvider>());
    }
}

// Consuming applications can now write:
CredentialFrom.Vault("secret/data/my-api/key");
```

> **Important:** Always use a distinct `Source` name per secret store. `Source` and `Key` are combined to form composite cache keys (such as the Cognito token cache key), so reusing a `Source` name across different stores can cause cache collisions if two stores happen to share a key name.

## Requirements & dependencies

- **.NET 10 SDK (C# 14):** Required because shared packages extend `CredentialFrom` using C# 14 static `extension` members.
- **`Microsoft.Extensions.DependencyInjection.Abstractions`:** This is the package's only external dependency. `CredentialReference.Register` needs `IServiceCollection` so each credential source can self-register its provider during `HttpClient` setup. Because this abstractions package is lightweight and already included in every ASP.NET Core application, it adds no effective overhead.
