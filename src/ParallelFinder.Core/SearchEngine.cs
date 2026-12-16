using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace ParallelFinder.Core;

/// <summary>平行搜尋：一邊列舉檔案，一邊由多個執行緒同時讀取與比對。</summary>
public static class SearchEngine
{
    /// <param name="options">搜尋條件。</param>
    /// <param name="progress">進度，搜尋期間可從其他執行緒讀取。</param>
    /// <param name="onHits">每個有符合內容的檔案呼叫一次。呼叫之間不會重疊，但檔案順序不固定。</param>
    /// <param name="cancellationToken">取消搜尋。</param>
    /// <exception cref="ArgumentException">搜尋條件不合法。</exception>
    /// <exception cref="DirectoryNotFoundException">目錄不存在。</exception>
    public static SearchOutcome Run(
        SearchOptions options, SearchProgress progress,
        Action<IReadOnlyList<SearchHit>> onHits, CancellationToken cancellationToken = default)
    {
        var matcher = LineMatcher.Create(options);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxHits);
        if (!Directory.Exists(options.Directory))
            throw new DirectoryNotFoundException($"找不到目錄：{options.Directory}");

        var files = new FileWalker(options, progress).EnumerateFiles(cancellationToken);
        // NoBuffering：檔案大小差異很大，一次只領一個檔案，負載才平均
        var partitioner = Partitioner.Create(files, EnumerablePartitionerOptions.NoBuffering);
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Max(1, options.MaxDegreeOfParallelism),
            CancellationToken = cancellationToken,
        };

        ReserveThreads(parallelOptions.MaxDegreeOfParallelism);
        var reportLock = new Lock();
        var remaining = options.MaxHits;

        try
        {
            var result = Parallel.ForEach(partitioner, parallelOptions, (path, state) =>
            {
                var hits = SearchFile(path, matcher, options, progress, cancellationToken);
                if (hits.Count == 0) return;

                lock (reportLock)
                {
                    if (remaining == 0) return;
                    var accepted = hits.Count <= remaining ? hits : hits.Take(remaining).ToArray();
                    remaining -= accepted.Count;
                    progress.AddMatchedFile(accepted.Count);
                    onHits(accepted);
                    if (remaining == 0) state.Stop();
                }
            });
            if (cancellationToken.IsCancellationRequested) return SearchOutcome.Cancelled;
            return remaining == 0 ? SearchOutcome.HitLimitReached : SearchOutcome.Completed;
        }
        catch (OperationCanceledException)
        {
            return SearchOutcome.Cancelled;
        }
    }

    /// <summary>
    /// 讀檔會長時間占用執行緒集區。預留足夠的執行緒，搜尋才能立即全速，
    /// 且不會讓預覽等其他背景工作排不到執行緒。
    /// </summary>
    private static void ReserveThreads(int searchThreads)
    {
        ThreadPool.GetMinThreads(out var workers, out var completionPorts);
        var needed = searchThreads + Environment.ProcessorCount;
        if (workers < needed) ThreadPool.SetMinThreads(needed, completionPorts);
    }

    private static IReadOnlyList<SearchHit> SearchFile(
        string path, LineMatcher matcher, SearchOptions options, SearchProgress progress, CancellationToken cancellationToken)
    {
        if (options.SkipBinaryFiles && BinaryFileTypes.Contains(path))
        {
            progress.AddBinarySkipped();
            return [];
        }

        try
        {
            var result = FileSearcher.Search(path, matcher, options.SkipBinaryFiles, options.MaxHits, cancellationToken);
            if (result.SkippedAsBinary) progress.AddBinarySkipped();
            else progress.AddScanned(result.BytesRead);
            return result.Hits;
        }
        catch (RegexMatchTimeoutException)
        {
            progress.AddError(path, "正規表示式比對逾時，此檔案未完成搜尋。");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            progress.AddError(path, ex.Message);
        }
        return [];
    }
}
