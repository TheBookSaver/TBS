using TBS.DataAccess.PostgreSQL;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace TBS.Admin;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging(builder => builder.AddDebug());
        services.AddSingleton<IMerchantRepository, MerchantRepository>();
        services.AddSingleton<ISiteVersionRepository, SiteVersionRepository>();
        services.AddSingleton<IMerchantFeedRepository, MerchantFeedRepository>();
        services.AddSingleton<IMerchantContactRepository, MerchantContactRepository>();
        services.AddSingleton<IContactRoleRepository, ContactRoleRepository>();
        services.AddSingleton<ICorrelationSettingsRepository, CorrelationSettingsRepository>();
        services.AddSingleton<IFeedSchemaRepository, FeedSchemaRepository>();
        services.AddSingleton<IPromotionRuleRepository, PromotionRuleRepository>();
        services.AddSingleton<IPromotionRuleResolver, PromotionRuleResolver>();
        services.AddSingleton<ICoverCandidateRepository, CoverCandidateRepository>();
        services.AddHttpClient();
        services.AddTransient<MainForm>();

        using var provider = services.BuildServiceProvider();
        Application.Run(provider.GetRequiredService<MainForm>());
    }
}
