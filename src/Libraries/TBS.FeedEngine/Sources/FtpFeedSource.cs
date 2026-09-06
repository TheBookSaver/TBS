using TBS.DataModel;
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
}
