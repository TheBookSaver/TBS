using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TBS.ServiceDefaults.Options;

/// <summary>
/// Options registration that fails at startup rather than at first use.
/// </summary>
public static class OptionsRegistrationExtensions
{
    /// <summary>
    /// Binds <typeparamref name="TOptions"/> from <paramref name="sectionName"/>,
    /// runs its DataAnnotations validation, and does so during startup.
    ///
    /// <c>ValidateOnStart</c> is the point of this helper. Without it, options
    /// validation runs lazily on first resolution, which for a background
    /// worker can be minutes after the process reports healthy. A misconfigured
    /// service should fail immediately and visibly, not once it happens to run
    /// its first cycle.
    /// </summary>
    public static IServiceCollection AddValidatedOptions<TOptions>(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName)
        where TOptions : class
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionName);

        services.AddOptions<TOptions>()
                .Bind(configuration.GetSection(sectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

        return services;
    }

    /// <summary>
    /// Registers <see cref="WorkerOptions"/> from its conventional section.
    /// </summary>
    public static IServiceCollection AddWorkerOptions(
        this IServiceCollection services,
        IConfiguration configuration) =>
        services.AddValidatedOptions<WorkerOptions>(configuration, WorkerOptions.SectionName);
}
