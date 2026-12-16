using System.Text.RegularExpressions;

namespace ParallelFinder.Core;

/// <summary>找出一行文字中所有符合搜尋條件的範圍，供畫面標記使用。</summary>
public sealed class MatchHighlighter
{
    private readonly LineMatcher _matcher;

    private MatchHighlighter(LineMatcher matcher) => _matcher = matcher;

    /// <exception cref="ArgumentException">搜尋條件不合法。</exception>
    public static MatchHighlighter Create(SearchOptions options) => new(LineMatcher.Create(options));

    public IReadOnlyList<MatchRange> Find(string line)
    {
        var ranges = new List<MatchRange>();
        try
        {
            _matcher.FindRanges(line, 0, line.Length, ranges);
        }
        catch (RegexMatchTimeoutException)
        {
            // 標記只是輔助，逾時就保留已找到的部分，不影響檔案顯示
        }
        return ranges;
    }
}
