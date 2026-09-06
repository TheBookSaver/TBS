namespace TBS.DataAccess.Elastic;

/// <summary>A book's current price metadata as stored in Elasticsearch.</summary>
/// <param name="CoreProductId">The CoreProduct id (also the ES document _id).</param>
/// <param name="MinPrice">Cheapest offer, or null if the document has no price yet.</param>
public readonly record struct BookPriceSnapshot(int CoreProductId, decimal? MinPrice);

/// <summary>A price update to apply to an existing book document.</summary>
/// <param name="CoreProductId">The CoreProduct id (also the ES document _id).</param>
/// <param name="MinPrice">New cheapest offer across all merchants.</param>
/// <param name="PriceChange">Signed delta versus the value last written to Elasticsearch.</param>
/// <param name="PriceUpdatedAt">Timestamp of the newest price observation behind this value.</param>
public readonly record struct BookPriceUpdate(
    int      CoreProductId,
    decimal  MinPrice,
    decimal? PriceChange,
    DateTime PriceUpdatedAt);
