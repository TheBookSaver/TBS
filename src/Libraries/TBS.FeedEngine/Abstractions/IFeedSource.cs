using TBS.DataModel;

namespace TBS.FeedEngine.Abstractions;

public interface IFeedSource
{
    /// <summary>HTTP | FTP | API | LOCAL</summary>
    string SourceType { get; }
    Task<Result<Stream>> FetchAsync(int merchantId, CancellationToken ct = default);
}
