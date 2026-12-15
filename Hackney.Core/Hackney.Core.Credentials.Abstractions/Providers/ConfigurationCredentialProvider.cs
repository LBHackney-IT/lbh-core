using Microsoft.Extensions.Configuration;

namespace Hackney.Core.Credentials;

public sealed class ConfigurationCredentialProvider(IConfiguration configuration) : ICredentialProvider
{
    private readonly IConfiguration _configuration =
        configuration ?? throw new ArgumentNullException(nameof(configuration));

    public Task<string> GetValueAsync(string key, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ct.ThrowIfCancellationRequested();

        var value = _configuration[key];

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"Configuration value '{key}' is not set or is empty.");
        }

        return Task.FromResult(value);
    }
}
