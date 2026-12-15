using AwesomeAssertions;
using Hackney.Core.Credentials;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hackney.Core.Tests.Credentials.Abstractions;

public class CredentialFromTests
{
    #region Custom(key, provider)

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Custom_NullOrWhitespaceKey_Throws(string? credentialKey)
    {
        // arrange
        var credentialProvider = new StubCredentialProvider();

        // act
        Action createCustomCredentialReference = () =>
            CredentialFrom.Custom(credentialKey!, credentialProvider);

        // assert
        createCustomCredentialReference.Should().Throw<ArgumentException>().WithParameterName("key");
    }

    [Fact]
    public void Custom_NullProvider_Throws()
    {
        // act
        Action createCustomCredentialReference = () =>
            CredentialFrom.Custom("key", (ICredentialProvider)null!);

        // assert
        createCustomCredentialReference.Should().Throw<ArgumentNullException>().WithParameterName("provider");
    }

    [Fact]
    public void Custom_ReturnsReference_WithGivenKeyAndProviderTypeNameAsSource()
    {
        // act
        var credentialReference = CredentialFrom.Custom("VENDOR_API_KEY", new StubCredentialProvider());

        // assert
        credentialReference.Key.Should().Be("VENDOR_API_KEY");
        credentialReference.Source.Should().Be(nameof(StubCredentialProvider));
    }

    [Fact]
    public void Custom_Register_DoesNotAddAnyServices()
    {
        // arrange
        var services = new ServiceCollection();
        var credentialReference = CredentialFrom.Custom("key", new StubCredentialProvider());

        // act
        credentialReference.Register(services);

        // assert
        services.Should().BeEmpty();
    }

    [Fact]
    public void Custom_Resolve_ReturnsTheInstanceThatWasGiven()
    {
        // arrange
        var credentialProvider = new StubCredentialProvider();
        var credentialReference = CredentialFrom.Custom("key", credentialProvider);

        using var serviceProvider = new ServiceCollection().BuildServiceProvider();

        // act
        var resolvedCredentialProvider = credentialReference.Resolve(serviceProvider);

        // assert
        resolvedCredentialProvider.Should().BeSameAs(credentialProvider);
    }

    #endregion

    #region Custom<TProvider>(key)

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CustomGeneric_NullOrWhitespaceKey_Throws(string? credentialKey)
    {
        // act
        Action createGenericCredentialReference = () =>
            CredentialFrom.Custom<StubCredentialProvider>(credentialKey!);

        // assert
        createGenericCredentialReference.Should().Throw<ArgumentException>().WithParameterName("key");
    }

    [Fact]
    public void CustomGeneric_ReturnsReference_WithGivenKeyAndTypeNameAsSource()
    {
        // act
        var credentialReference = CredentialFrom.Custom<StubCredentialProvider>("my-key");

        // assert
        credentialReference.Key.Should().Be("my-key");
        credentialReference.Source.Should().Be(nameof(StubCredentialProvider));
    }

    [Fact]
    public void CustomGeneric_Register_AddsProviderAsSingleton()
    {
        // arrange
        var services = new ServiceCollection();
        var credentialReference = CredentialFrom.Custom<StubCredentialProvider>("key");

        // act
        credentialReference.Register(services);

        // assert
        var serviceDescriptor = services.Should().ContainSingle().Subject;
        serviceDescriptor.ServiceType.Should().Be<StubCredentialProvider>();
        serviceDescriptor.Lifetime.Should().Be(ServiceLifetime.Singleton);
    }

    [Fact]
    public void CustomGeneric_Register_WhenConsumerHasAlreadyRegisteredProvider_KeepsTheConsumersRegistration()
    {
        // arrange
        var consumerCredentialProvider = new StubCredentialProvider();
        var services = new ServiceCollection();
        services.AddSingleton(consumerCredentialProvider);

        var credentialReference = CredentialFrom.Custom<StubCredentialProvider>("key");

        // act
        credentialReference.Register(services);
        using var serviceProvider = services.BuildServiceProvider();
        var resolvedCredentialProvider = credentialReference.Resolve(serviceProvider);

        // assert
        services.Should().ContainSingle();
        resolvedCredentialProvider.Should().BeSameAs(consumerCredentialProvider);
    }

    [Fact]
    public void CustomGeneric_Resolve_BuildsProviderViaServiceProvider_WithItsDependencies()
    {
        // arrange
        var services = new ServiceCollection();
        services.AddSingleton<IFakeDependency>(new FakeDependency("hello"));

        var credentialReference = CredentialFrom.Custom<ProviderWithDependency>("key");
        credentialReference.Register(services);

        // act
        using var serviceProvider = services.BuildServiceProvider();
        var resolvedCredentialProvider = credentialReference.Resolve(serviceProvider);

        // assert
        resolvedCredentialProvider.Should().BeOfType<ProviderWithDependency>()
            .Which.FakeDependency.Text.Should().Be("hello");
    }

    // Behind the scenes, the Resolve calls IServiceProvider.GetRequiredService<ICredentialProvider>(),
    // which throws an InvalidOperationException when service registration for an input type does not exist.
    [Fact]
    public void CustomGeneric_Resolve_WhenRegisterWasNeverCalled_Throws()
    {
        // arrange
        var credentialReference = CredentialFrom.Custom<StubCredentialProvider>("key");
        using var serviceProvider = new ServiceCollection().BuildServiceProvider();

        // act
        Action resolveCredentialProvider = () => credentialReference.Resolve(serviceProvider);

        // assert
        resolveCredentialProvider.Should().Throw<InvalidOperationException>();
    }

    #endregion
}
