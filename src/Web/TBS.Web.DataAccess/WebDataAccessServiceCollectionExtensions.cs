using Microsoft.Extensions.DependencyInjection;

namespace TBS.Web.DataAccess;

/// <summary>Registers the user-database repositories.</summary>
public static class WebDataAccessServiceCollectionExtensions
{
    public static IServiceCollection AddTbsWebDataAccess(this IServiceCollection services)
    {
        // Singleton: the factory only reads a connection string once. Pooling is
        // handled by Npgsql itself, so there is nothing per-request to hold.
        services.AddSingleton<WebConnectionFactory>();

        services.AddScoped<IMerchantUserRepository, MerchantUserRepository>();
        services.AddScoped<IWishlistRepository, WishlistRepository>();
        services.AddScoped<IConsentRepository, ConsentRepository>();
        services.AddScoped<IAffiliateClickRepository, AffiliateClickRepository>();
        services.AddScoped<IFxRateRepository, FxRateRepository>();

        return services;
    }
}
