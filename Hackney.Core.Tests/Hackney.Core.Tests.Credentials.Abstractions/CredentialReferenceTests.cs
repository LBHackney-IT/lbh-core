using System.Reflection;
using AwesomeAssertions;
using Hackney.Core.Credentials;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hackney.Core.Tests.Credentials.Abstractions;

public class CredentialReferenceTests
{
    #region Public contract

    [Fact]
    public void CredentialReference_PublicContract_HasNotChanged()
    {
        // arrange
        var credentialReferenceType = typeof(CredentialReference);
        var nullabilityContext = new NullabilityInfoContext();

        // act
        var constructorParameters = credentialReferenceType
            .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .Single()
            .GetParameters();

        // assert
        credentialReferenceType.FullName.Should().Be("Hackney.Core.Credentials.CredentialReference");
        credentialReferenceType.IsSealed.Should().BeTrue();

        constructorParameters.Select(constructorParameter =>
            (constructorParameter.Name, constructorParameter.ParameterType)).Should().Equal(
            ("Source", typeof(string)),
            ("Key", typeof(string)),
            ("Register", typeof(Action<IServiceCollection>)),
            ("Resolve", typeof(Func<IServiceProvider, ICredentialProvider>)));

        constructorParameters.Should().AllSatisfy(constructorParameter =>
            nullabilityContext.Create(constructorParameter).ReadState.Should().Be(NullabilityState.NotNull));
    }

    #endregion
}
