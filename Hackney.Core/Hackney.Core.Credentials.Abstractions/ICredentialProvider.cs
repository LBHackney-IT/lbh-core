namespace Hackney.Core.Credentials;

public interface ICredentialProvider
{
    Task<string> GetValueAsync(string key, CancellationToken ct = default);
}
