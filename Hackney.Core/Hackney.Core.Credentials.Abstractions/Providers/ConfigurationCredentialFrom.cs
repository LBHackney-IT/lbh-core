using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hackney.Core.Credentials;

public static class ConfigurationCredentialFrom
{
    extension(CredentialFrom)
    {
        public static CredentialReference Configuration(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);

            return new CredentialReference(
                Source: "Configuration",
                Key: key,
                Register: static services => services.TryAddSingleton<ConfigurationCredentialProvider>(),
                Resolve: static sp => sp.GetRequiredService<ConfigurationCredentialProvider>());
        }
    }
}
