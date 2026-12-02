using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hackney.Core.Testing.Sns;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Extension method to add the <see cref="ISnsFixture"/> to the DI container 
    /// so that it can be used in tests.
    /// Verifiers are created per topic by <see cref="ISnsFixture.CreateSnsTopic{T}"/> — they are not registered in DI.
    /// </summary>
    /// <param name="services">The ServiceCollection</param>
    /// <returns>The ServiceCollection</returns>
    public static IServiceCollection ConfigureSnsFixture(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<ISnsFixture, SnsFixture>();
        return services;
    }
}
