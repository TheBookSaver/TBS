using System.Text;
using TBS.DataModel;
using TBS.DataModel.Models.Merchant;
using TBS.FeedEngine.Abstractions;

namespace TBS.EndToEnd.Tests.Fakes;

/// <summary>
/// Serves feed pages from checked-in fixture files instead of over HTTP.
///
/// Implements <see cref="IFeedSource"/> so it can be injected straight into a
/// real provider. Nothing here substitutes for HttpFeedSource's own behaviour
/// (retries, rate limiting, URL building) — those are that class's concern and
/// are not what this test is asserting.
/// </summary>
internal sealed class FakeFeedSource : IFeedSource
{
    private readonly IReadOnlyList<string> _pagesInOrder;

    /// <summary>Page numbers this source was asked for, in call order.</summary>
    public List<int?> RequestedPages { get; } = [];

    private FakeFeedSource(IReadOnlyList<string> pagesInOrder) => _pagesInOrder = pagesInOrder;

    public string SourceType => "LOCAL";

    /// <summary>
    /// Builds a source whose pages are the named fixture files, served in the
    /// order given. Requests past the end reuse the final page, which is how a
    /// real feed behaves once it has been exhausted.
    /// </summary>
    public static FakeFeedSource FromFixtures(params string[] fixtureFileNames)
    {
        ArgumentNullException.ThrowIfNull(fixtureFileNames);
        if (fixtureFileNames.Length == 0)
            throw new ArgumentException("At least one fixture is required.", nameof(fixtureFileNames));

        var contents = fixtureFileNames.Select(FeedFixtures.ReadAllText).ToList();
        return new FakeFeedSource(contents);
    }

    public Task<Result<Stream>> FetchAsync(int merchantId, CancellationToken ct = default) =>
        Task.FromResult(Result<Stream>.Ok(StreamFor(0)));

    public Task<Result<Stream>> FetchPageAsync(MerchantFeed feed, int? pageNumber, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(feed);
        RequestedPages.Add(pageNumber);

        // A null page number means the feed is not paginated, so there is only
        // ever page one to serve.
        var startValue = feed.PagingStartValue ?? 1;
        var index = pageNumber is null ? 0 : pageNumber.Value - startValue;

        if (index < 0)
            return Task.FromResult(Result<Stream>.Fail(
                $"Page {pageNumber} is before the feed's start value {startValue}."));

        return Task.FromResult(Result<Stream>.Ok(StreamFor(index)));
    }

    private Stream StreamFor(int index) =>
        new MemoryStream(Encoding.UTF8.GetBytes(_pagesInOrder[Math.Min(index, _pagesInOrder.Count - 1)]));
}
