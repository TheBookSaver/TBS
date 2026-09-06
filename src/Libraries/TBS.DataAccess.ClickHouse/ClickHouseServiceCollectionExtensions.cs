using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace TBS.DataAccess.ClickHouse;

/// <summary>
/// Registration helpers for the two ClickHouse databases.
///
/// ClickHouse A (<c>thebooksaver</c>) holds the raw merchant catalogue and the
/// correlation mapping. ClickHouse B (<c>thebooksaver_rt</c>) holds real-time
/// price and click data. Several services need repositories from both, and
/// because both are reached through the same
/// <see cref="ClickHouseConnectionFactory"/> type, a plain
/// <c>AddSingleton&lt;ClickHouseConnectionFactory&gt;</c> can only ever
/// register one of them.
///
/// The legacy services each worked around this inline, constructing the second
/// factory by hand and hand-rolling a repository closure. That workaround was
/// copied into four different Program.cs files with slightly different logger
/// resolution in each. Centralising it here means a service asks for the
/// database it needs and gets a correctly wired repository.
/// </summary>
public static class ClickHouseServiceCollectionExtensions
{
    public const string DatabaseA = "ClickHouseA";
    public const string DatabaseB = "ClickHouseB";

    /// <summary>
    /// Registers the ClickHouse A repositories: the raw merchant catalogue and
    /// the correlation mapping.
    /// </summary>
    public static IServiceCollection AddClickHouseA(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var factory = new ClickHouseConnectionFactory(configuration, DatabaseA);

        services.AddSingleton<IMerchantProductRepository>(sp =>
            new MerchantProductRepository(factory, sp.GetRequiredService<ILogger<MerchantProductRepository>>()));

        services.AddSingleton<IProductCoreMappingRepository>(sp =>
            new ProductCoreMappingRepository(factory, sp.GetRequiredService<ILogger<ProductCoreMappingRepository>>()));

        return services;
    }

    /// <summary>
    /// Registers the ClickHouse B repositories: real-time price and click data.
    /// </summary>
    public static IServiceCollection AddClickHouseB(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var factory = new ClickHouseConnectionFactory(configuration, DatabaseB);

        services.AddSingleton<IPriceEntryRepository>(sp =>
            new PriceEntryRepository(factory, sp.GetRequiredService<ILogger<PriceEntryRepository>>()));

        services.AddSingleton<IProductOfferRepository>(sp =>
            new ProductOfferRepository(factory, sp.GetRequiredService<ILogger<ProductOfferRepository>>()));

        services.AddSingleton<IClickEventRepository>(sp =>
            new ClickEventRepository(factory, sp.GetRequiredService<ILogger<ClickEventRepository>>()));

        return services;
    }
}
