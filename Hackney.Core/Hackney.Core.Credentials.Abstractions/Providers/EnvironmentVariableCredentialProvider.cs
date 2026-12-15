namespace Hackney.Core.Credentials;

public sealed class EnvironmentVariableCredentialProvider : ICredentialProvider
{
    private readonly Func<string, string?> _getVariable;

    public EnvironmentVariableCredentialProvider()
        : this(Environment.GetEnvironmentVariable)
    {
    }

    internal EnvironmentVariableCredentialProvider(Func<string, string?> getVariable)
    {
        ArgumentNullException.ThrowIfNull(getVariable);
        _getVariable = getVariable;
    }

    public Task<string> GetValueAsync(string key, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ct.ThrowIfCancellationRequested();

        var value = _getVariable(key);

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"Environment variable '{key}' is not set or is empty.");
        }

        return Task.FromResult(value);
    }
}
