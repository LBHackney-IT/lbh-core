using AwesomeAssertions;
using Hackney.Core.Credentials;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hackney.Core.Credentials.Abstractions.Tests;

public sealed class ConfigurationCredentialFromTests
{
    #region Configuration(key validation)

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Configuration_WhenKeyIsNullOrWhiteSpace_ThrowsArgumentException(string? invalidCredentialKey)
    {
        // arrange
        Action createConfigurationCredentialReference =
            () => CredentialFrom.Configuration(invalidCredentialKey!);

        // act, assert
        createConfigurationCredentialReference.Should().Throw<ArgumentException>();
    }

    #endregion

    #region Provider registration and resolution

    [Fact]
    public async Task Configuration_RegistersSingletonAndResolvesValuesFromIConfiguration()
    {
        // arrange
        var services = new ServiceCollection();

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Services:Tenure:Token"] = "configured-token"
            })
            .Build();

        services.AddSingleton(configuration);

        var credentialReference = CredentialFrom.Configuration("Services:Tenure:Token");
        credentialReference.Register(services);
        credentialReference.Register(services); // Verify TryAddSingleton avoids duplicate descriptors

        // act
        using var serviceProvider = services.BuildServiceProvider();
        var firstCredentialProvider = credentialReference.Resolve(serviceProvider);
        var secondCredentialProvider = credentialReference.Resolve(serviceProvider);

        var credentialValue = await firstCredentialProvider.GetValueAsync(
            credentialReference.Key,
            TestContext.Current.CancellationToken);

        // assert
        credentialReference.Source.Should().Be("Configuration");
        credentialReference.Key.Should().Be("Services:Tenure:Token");

        services.Should().ContainSingle(serviceDescriptor =>
            serviceDescriptor.ServiceType == typeof(ConfigurationCredentialProvider));

        firstCredentialProvider.Should().BeOfType<ConfigurationCredentialProvider>();
        secondCredentialProvider.Should().BeSameAs(firstCredentialProvider);

        credentialValue.Should().Be("configured-token");
    }

    // similar assertion as above, but explicit, and the initial registration is done via different mechanism
    [Fact]
    public void Configuration_WhenProviderAlreadyRegistered_PreservesExistingRegistration()
    {
        // arrange
        var services = new ServiceCollection();

        var existingConfiguration = new ConfigurationBuilder().Build();
        var existingConfigurationCredentialProvider = new ConfigurationCredentialProvider(existingConfiguration);
        services.AddSingleton(existingConfigurationCredentialProvider);

        var credentialReference = CredentialFrom.Configuration("Any:Key");
        credentialReference.Register(services);

        // act
        using var serviceProvider = services.BuildServiceProvider();
        var resolvedConfigurationCredentialProvider = credentialReference.Resolve(serviceProvider);

        // assert
        services.Should().ContainSingle(serviceDescriptor =>
            serviceDescriptor.ServiceType == typeof(ConfigurationCredentialProvider));

        resolvedConfigurationCredentialProvider.Should().BeSameAs(existingConfigurationCredentialProvider);
    }

    #endregion

    #region Resolution failure

    // I wondered if this would be better caught during registration, however, in that event environment
    // registration and http client registration would need to become order-dependent. This could cause issues
    // due to consumer needing to be aware if this implementation detail nuance :/
    // with that in mind, perhaps, throw on runtime isn't horrible - anything that gets released requires a
    // smoke test on development environments regardless, which would catch any such configuration issues.
    [Fact]
    public void Configuration_WhenIConfigurationIsNotRegistered_ResolveThrowsInvalidOperationException()
    {
        // arrange
        var services = new ServiceCollection();

        // note how configuration provider is registered, but its internal IConfiguration dependency isn't!
        var credentialReference = CredentialFrom.Configuration("Any:Key");
        credentialReference.Register(services);

        using var serviceProvider = services.BuildServiceProvider();

        // act
        Action resolveConfigurationCredentialProvider =
            () => credentialReference.Resolve(serviceProvider);

        // assert
        resolveConfigurationCredentialProvider.Should().Throw<InvalidOperationException>();
    }

    #endregion
}
