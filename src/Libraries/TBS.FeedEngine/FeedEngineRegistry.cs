using TBS.FeedEngine.Abstractions;
using Microsoft.Extensions.Logging;

namespace TBS.FeedEngine;

/// <summary>
/// Resolves the correct IMerchantProvider at runtime based on a feed's MerchantFeed.ProviderType.
/// Adding a new feed = new DB row only. No code changes required unless a new ProviderType is needed.
/// </summary>
public class FeedEngineRegistry
{
    private readonly Dictionary<string, IMerchantProvider> _providers;
    private readonly ILogger<FeedEngineRegistry> _logger;

    public FeedEngineRegistry(
        IEnumerable<IMerchantProvider> providers,
        ILogger<FeedEngineRegistry> logger)
    {
        _logger    = logger;
        _providers = providers.ToDictionary(p => p.ProviderType, StringComparer.OrdinalIgnoreCase);
        _logger.LogInformation("FeedEngineRegistry loaded {Count} providers: {Types}",
            _providers.Count, string.Join(", ", _providers.Keys));
    }

    public IMerchantProvider Resolve(string providerType)
    {
        if (_providers.TryGetValue(providerType, out var provider))
            return provider;

        _logger.LogWarning(
            "No provider found for ProviderType '{Type}'. Falling back to GenericCsv.",
            providerType);

        return _providers["GenericCsv"];
    }
}
