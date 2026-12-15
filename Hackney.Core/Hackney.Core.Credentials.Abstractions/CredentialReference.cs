using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace Hackney.Core.Credentials;

// Points at one credential value, and carries what is needed to register and resolve the store that holds it.
// Register runs at startup (TryAdd, so it is safe to run many times); Resolve runs when the value is needed.
[ExcludeFromCodeCoverage] // Pure positional record with no custom logic, so tests would only test the C# language itself
public sealed record CredentialReference(
    string Source,
    string Key,
    Action<IServiceCollection> Register,
    Func<IServiceProvider, ICredentialProvider> Resolve);
