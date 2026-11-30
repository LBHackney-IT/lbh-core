using Amazon.SimpleNotificationService;
using Amazon.SQS;
using AwesomeAssertions;
using Hackney.Core.Testing.Sns;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace Hackney.Core.Tests.Testing.Sns;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void ConfigureSnsFixture_GivenNullServices_ThrowsArgumentNullException()
    {
        // arrange
        // Non-NRT consumers can pass null; runtime must still reject it.
        Action act = () => ServiceCollectionExtensions.ConfigureSnsFixture(null!);

        // act + assert
        act.Should().Throw<ArgumentNullException>().Where(ex => ex.ParamName == "services");
    }

    [Fact]
    public void ConfigureSnsFixture_GivenEmptyServiceCollection_RegistersSingletonFixtureAndVerifier()
    {
        // arrange
        var services = new ServiceCollection();

        // act
        services.ConfigureSnsFixture();

        // assert
        var fixtureRegistration = services.Single(x => x.ServiceType == typeof(ISnsFixture));
        fixtureRegistration.Lifetime.Should().Be(ServiceLifetime.Singleton);
        fixtureRegistration.ImplementationType.Should().Be(typeof(SnsFixture));

        var verifierRegistration = services.Single(x => x.ServiceType == typeof(ISnsEventVerifier));
        verifierRegistration.Lifetime.Should().Be(ServiceLifetime.Singleton);
        verifierRegistration.ImplementationType.Should().Be(typeof(SnsEventVerifier));
    }

    [Fact]
    public void ConfigureSnsFixture_GivenCalledTwice_RegistersEachServiceOnlyOnce()
    {
        // arrange
        // TryAdd must keep a second call from duplicating singletons (e.g. factory + Startup both wire it).
        var services = new ServiceCollection();

        // act
        services.ConfigureSnsFixture();
        services.ConfigureSnsFixture();

        // assert
        services.Count(x => x.ServiceType == typeof(ISnsFixture)).Should().Be(1);
        services.Count(x => x.ServiceType == typeof(ISnsEventVerifier)).Should().Be(1);
    }

    [Fact]
    public void ConfigureSnsFixture_GivenServiceCollection_ReturnsSameInstance()
    {
        // arrange
        var services = new ServiceCollection();

        // act
        var returned = services.ConfigureSnsFixture();

        // assert
        returned.Should().BeSameAs(services);
    }

    [Fact]
    public void ConfigureSnsFixture_GivenSnsAndSqsRegistered_ResolvesUsableFixture()
    {
        // arrange
        // Optional IAmazonSQS injection lets hosts supply a client; otherwise Localstack_SnsServiceUrl is used.
        var mockSns = new Mock<IAmazonSimpleNotificationService>();
        var mockSqs = new Mock<IAmazonSQS>();
        var services = new ServiceCollection();

        services.AddSingleton(mockSns.Object);
        services.AddSingleton(mockSqs.Object);
        services.ConfigureSnsFixture();

        // act
        var fixture = services.BuildServiceProvider().GetRequiredService<ISnsFixture>();

        // assert
        fixture.Should().BeOfType<SnsFixture>();
        fixture.SimpleNotificationService.Should().BeSameAs(mockSns.Object);
        fixture.AmazonSQS.Should().BeSameAs(mockSqs.Object);
    }
}
