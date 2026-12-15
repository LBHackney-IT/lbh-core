using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hackney.Core.Credentials;

// Entry point for saying where a credential comes from. Other packages add options to it
// (e.g. Hackney.Core.ParametersAndSecrets adds SecretsManager and ParameterStore).
public static class CredentialFrom
{
    public static CredentialReference Custom(string key, ICredentialProvider provider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(provider);

        return new CredentialReference(provider.GetType().Name, key, _ => { }, _ => provider);
    }

    // This overload is for when the provider is created by DI, so it can have its own dependencies resolved by DI
    public static CredentialReference Custom<TProvider>(string key) where TProvider : class, ICredentialProvider
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        return new CredentialReference(
            typeof(TProvider).Name,
            key,
            services => services.TryAddSingleton<TProvider>(),
            sp => sp.GetRequiredService<TProvider>());
    }
}
