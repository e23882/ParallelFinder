namespace ParallelFinder.Core;

internal readonly record struct FileSearchResult(IReadOnlyList<SearchHit> Hits, long BytesRead, bool SkippedAsBinary);

/// <summary>搜尋單一檔案。</summary>
internal static class FileSearcher
{
    public static FileSearchResult Search(
        string path, LineMatcher matcher, bool skipBinary, int maxHits, CancellationToken cancellationToken)
    {
        var hits = new List<SearchHit>();
        var result = TextBlockReader.Read(path, skipBinary, (text, firstLineNumber) =>
        {
            matcher.FindMatches(text, firstLineNumber, path, hits, maxHits, cancellationToken);
            return hits.Count < maxHits;
        }, cancellationToken);
        return new FileSearchResult(hits, result.BytesRead, result.SkippedAsBinary);
    }
}
