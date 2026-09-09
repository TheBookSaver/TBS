using TBS.DataModel;
using TBS.DataModel.Models.Merchant;
using TBS.FeedEngine.Abstractions;

namespace TBS.FeedEngine.Sources;

public class FtpFeedSource : IFeedSource
{
    public string SourceType => "FTP";

    public Task<Result<Stream>> FetchAsync(int merchantId, CancellationToken ct = default)
    {
        // TODO: Implement using FluentFTP or WinSCP .NET assembly
        return Task.FromResult(Result<Stream>.Fail("Not implemented"));
    }

    /// <summary>
    /// FTP feeds are whole files rather than paged endpoints, so there is no
    /// per-page fetch to perform. Fails explicitly instead of quietly falling
    /// back to an unpaged fetch, which would silently ingest page one only.
    /// </summary>
    public Task<Result<Stream>> FetchPageAsync(MerchantFeed feed, int? pageNumber, CancellationToken ct = default)
    {
        // TODO: Implement alongside FetchAsync.
        return Task.FromResult(Result<Stream>.Fail("Not implemented"));
    }
}
