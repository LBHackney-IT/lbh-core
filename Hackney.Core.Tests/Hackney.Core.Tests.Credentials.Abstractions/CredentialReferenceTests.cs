using System.Reflection;
using AwesomeAssertions;
using Hackney.Core.Credentials;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hackney.Core.Tests.Credentials.Abstractions;

public class CredentialReferenceTests
{
    [Fact]
    public void CredentialReference_PublicContract_HasNotChanged()
    {
        var type = typeof(CredentialReference);
        var nullabilityContext = new NullabilityInfoContext();

        type.FullName.Should().Be("Hackney.Core.Credentials.CredentialReference");
        type.IsSealed.Should().BeTrue();

        var parameters = type
            .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .Single()
            .GetParameters();

        parameters.Select(p => (p.Name, p.ParameterType)).Should().Equal(
            ("Source", typeof(string)),
            ("Key", typeof(string)),
            ("Register", typeof(Action<IServiceCollection>)),
            ("Resolve", typeof(Func<IServiceProvider, ICredentialProvider>)));

        parameters.Should().AllSatisfy(p =>
            nullabilityContext.Create(p).ReadState.Should().Be(NullabilityState.NotNull));
    }
}
