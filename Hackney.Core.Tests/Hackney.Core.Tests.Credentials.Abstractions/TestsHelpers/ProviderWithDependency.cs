using Hackney.Core.Credentials;

namespace Hackney.Core.Tests.Credentials.Abstractions;

public interface IFakeDependency { string Text { get; } }
public sealed class FakeDependency(string dependencyText) : IFakeDependency { public string Text { get; } = dependencyText; }

// Has a constructor dependency, to prove the container builds it
public sealed class ProviderWithDependency(IFakeDependency fakeDependency) : ICredentialProvider
{
    public IFakeDependency FakeDependency { get; } = fakeDependency;
    public Task<string> GetValueAsync(string credentialKey, CancellationToken cancellationToken = default) =>
        Task.FromResult($"{FakeDependency.Text}:{credentialKey}");
}
