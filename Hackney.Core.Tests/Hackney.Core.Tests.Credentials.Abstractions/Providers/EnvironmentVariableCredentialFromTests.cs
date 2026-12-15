using AwesomeAssertions;
using Hackney.Core.Credentials;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hackney.Core.Credentials.Abstractions.Tests;

public sealed class EnvironmentVariableCredentialFromTests
{
    #region EnvironmentVariable(name validation)

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EnvironmentVariable_WhenNameIsNullOrWhiteSpace_ThrowsArgumentException(string? invalidName)
    {
        // arrange
        var createCredentialWrapper = () => CredentialFrom.EnvironmentVariable(invalidName!);

        // act, assert
        createCredentialWrapper.Should().Throw<ArgumentException>();
    }

    #endregion

    #region Metadata and provider registration

    [Fact]
    public void EnvironmentVariable_SetsExpectedMetadataAndResolvesSharedSingleton()
    {
        // arrange
        var firstCredentialReference = CredentialFrom.EnvironmentVariable("API_KEY_ONE");
        var secondCredentialReference = CredentialFrom.EnvironmentVariable("API_KEY_TWO");

        // act, assert - sets metadata
        firstCredentialReference.Source.Should().Be("EnvironmentVariable");
        firstCredentialReference.Key.Should().Be("API_KEY_ONE");

        secondCredentialReference.Source.Should().Be("EnvironmentVariable");
        secondCredentialReference.Key.Should().Be("API_KEY_TWO");

        var services = new ServiceCollection();
        firstCredentialReference.Register(services);
        secondCredentialReference.Register(services);

        services.Should().BeEmpty();

        using var serviceProvider = services.BuildServiceProvider();
        var firstCredentialProvider = firstCredentialReference.Resolve(serviceProvider);
        var secondCredentialProvider = secondCredentialReference.Resolve(serviceProvider);

        // main assert - returns the same provider (not to be confused with credential reference wrapper)
        firstCredentialProvider.Should().BeOfType<EnvironmentVariableCredentialProvider>();
        secondCredentialProvider.Should().BeSameAs(firstCredentialProvider);
    }

    #endregion
}
