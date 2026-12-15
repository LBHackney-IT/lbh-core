using Hackney.Core.Credentials;

namespace Hackney.Core.Tests.Credentials.Abstractions;

public sealed class StubCredentialProvider : ICredentialProvider
{
    public Task<string> GetValueAsync(string credentialKey, CancellationToken cancellationToken = default) =>
        Task.FromResult("stub");
}
