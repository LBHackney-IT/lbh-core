using AwesomeAssertions;
using Hackney.Core.Credentials;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hackney.Core.Tests.Credentials.Abstractions;

// Mirrors what Hackney.Core.ParametersAndSecrets will do from its own assembly
public static class TestCredentialFromExtensions
{
    extension(CredentialFrom)
    {
        public static CredentialReference TestCredentialSource(string credentialKey) =>
            new(
                "TestCredentialSource",
                credentialKey,
                services => services.AddSingleton<StubCredentialProvider>(),
                serviceProvider => serviceProvider.GetRequiredService<StubCredentialProvider>()
            );
    }
}

public class CredentialFromExtensionTests
{
    #region C# 14 static extension members

    [Fact]
    public void CredentialFrom_CanBeExtendedFromAnotherAssembly_WithStaticExtensionMembers()
    {
        // arrange
        const string credentialKey = "some-key";

        // act
        var credentialReference = CredentialFrom.TestCredentialSource(credentialKey);

        // assert
        credentialReference.Source.Should().Be("TestCredentialSource");
        credentialReference.Key.Should().Be(credentialKey);
    }

    [Fact]
    public void CredentialFrom_ExtensionMember_ProducesWorkingReference()
    {
        // arrange
        var services = new ServiceCollection();
        var credentialReference = CredentialFrom.TestCredentialSource("some-key");

        // act
        credentialReference.Register(services);

        using var serviceProvider = services.BuildServiceProvider();
        var resolvedCredentialProvider = credentialReference.Resolve(serviceProvider);

        // assert
        resolvedCredentialProvider.Should().BeOfType<StubCredentialProvider>();
    }

    #endregion
}
