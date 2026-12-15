using Hackney.Core.Credentials;

namespace Hackney.Core.Tests.Credentials.Abstractions;

public sealed class StubCredentialProvider : ICredentialProvider
{
    public Task<string> GetValueAsync(string key, CancellationToken ct = default) => Task.FromResult("stub");
}
