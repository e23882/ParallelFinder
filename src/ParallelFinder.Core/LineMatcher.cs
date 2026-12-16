using System.Text.RegularExpressions;

namespace ParallelFinder.Core;

/// <summary>在一段由完整行組成的文字中找出符合的行。實作必須可供多執行緒共用。</summary>
internal abstract class LineMatcher
{
    private const int MaxSnippetLength = 300;
    private const int SnippetLeadingContext = 80;
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    /// <summary>找出符合的行並加入 <paramref name="hits"/>，達到 <paramref name="maxHits"/> 即停止。</summary>
    public abstract void FindMatches(
        ReadOnlySpan<char> text, long firstLineNumber, string path,
        List<SearchHit> hits, int maxHits, CancellationToken cancellationToken);

    /// <exception cref="ArgumentException">搜尋內容為空、含換行，或正規表示式語法錯誤。</exception>
    public static LineMatcher Create(SearchOptions options)
    {
        if (string.IsNullOrEmpty(options.Query))
            throw new ArgumentException("請輸入要搜尋的內容。");
        if (options.Query.AsSpan().ContainsAny('\r', '\n'))
            throw new ArgumentException("搜尋內容不可包含換行。");

        if (!options.UseRegex)
            return new LiteralLineMatcher(options.Query, options.CaseSensitive, options.WholeWord);

        var pattern = options.WholeWord ? $@"\b(?:{options.Query})\b" : options.Query;
        var flags = RegexOptions.Compiled | RegexOptions.CultureInvariant
            | (options.CaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase);
        try
        {
            return new RegexLineMatcher(new Regex(pattern, flags, RegexTimeout));
        }
        catch (ArgumentException ex)
        {
            throw new ArgumentException($"正規表示式語法錯誤：{ex.Message}", ex);
        }
    }

    /// <summary>找出起點在 <paramref name="start"/> 到 <paramref name="end"/> 之間的所有符合範圍，不含空範圍。</summary>
    public abstract void FindRanges(ReadOnlySpan<char> line, int start, int end, List<MatchRange> ranges);

    protected SearchHit CreateHit(string path, long lineNumber, ReadOnlySpan<char> line, int matchIndex)
    {
        // 超長的行（例如 minified JS）只保留符合處附近的內容
        var start = line.Length <= MaxSnippetLength ? 0 : Math.Max(0, matchIndex - SnippetLeadingContext);
        var end = Math.Min(line.Length, start + MaxSnippetLength);
        var prefix = start > 0 ? "…" : "";
        var suffix = end < line.Length ? "…" : "";

        var ranges = new List<MatchRange>();
        FindRanges(line, matchIndex, end, ranges);

        while (start < end && char.IsWhiteSpace(line[start])) start++;
        while (end > start && char.IsWhiteSpace(line[end - 1])) end--;
        var snippet = line[start..end].ToString().Replace('\t', ' ').Replace('\0', ' ');

        return new SearchHit(path, lineNumber, matchIndex + 1, prefix + snippet + suffix)
        {
            Matches = [.. ranges
                .Select(r => (Start: Math.Max(r.Start, start), End: Math.Min(r.End, end)))
                .Where(r => r.End > r.Start)
                .Select(r => new MatchRange(r.Start - start + prefix.Length, r.End - r.Start))],
        };
    }
}

/// <summary>純文字比對。直接掃描整個區塊，只有命中時才計算行號，因此可完全受惠於 SIMD。</summary>
internal sealed class LiteralLineMatcher(string query, bool caseSensitive, bool wholeWord) : LineMatcher
{
    private readonly StringComparison _comparison =
        caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    public override void FindMatches(
        ReadOnlySpan<char> text, long firstLineNumber, string path,
        List<SearchHit> hits, int maxHits, CancellationToken cancellationToken)
    {
        var lineNumber = firstLineNumber;
        var lineStart = 0; // lineNumber 對應的行起點
        var position = 0;

        while (hits.Count < maxHits && position < text.Length)
        {
            var offset = text[position..].IndexOf(query, _comparison);
            if (offset < 0) return;

            var index = position + offset;
            if (wholeWord && !IsWholeWord(text, index))
            {
                position = index + 1;
                continue;
            }

            var skipped = text[lineStart..index];
            lineNumber += skipped.Count('\n');
            lineStart += skipped.LastIndexOf('\n') + 1;

            var remaining = text[index..].IndexOf('\n');
            var lineEnd = remaining < 0 ? text.Length : index + remaining;
            hits.Add(CreateHit(path, lineNumber, text[lineStart..lineEnd].TrimEnd('\r'), index - lineStart));
            position = lineEnd; // 每行只列一次
        }
    }

    public override void FindRanges(ReadOnlySpan<char> line, int start, int end, List<MatchRange> ranges)
    {
        var limit = Math.Min(line.Length, end + query.Length - 1);
        var position = start;
        while (position < limit)
        {
            var offset = line[position..limit].IndexOf(query, _comparison);
            if (offset < 0) return;

            var index = position + offset;
            if (wholeWord && !IsWholeWord(line, index))
            {
                position = index + 1;
                continue;
            }
            ranges.Add(new MatchRange(index, query.Length));
            position = index + query.Length;
        }
    }

    private bool IsWholeWord(ReadOnlySpan<char> text, int index)
    {
        var end = index + query.Length;
        return (index == 0 || !IsWordBoundaryBroken(text[index - 1], query[0]))
            && (end >= text.Length || !IsWordBoundaryBroken(query[^1], text[end]));
    }

    private static bool IsWordBoundaryBroken(char left, char right) => IsWordChar(left) && IsWordChar(right);
    private static bool IsWordChar(char c) => c == '_' || char.IsLetterOrDigit(c);
}

/// <summary>正規表示式比對。逐行執行，讓 ^ 與 $ 對應行首與行尾，且不會跨行。</summary>
internal sealed class RegexLineMatcher(Regex regex) : LineMatcher
{
    private const int CancellationCheckMask = 0x3FF;

    public override void FindRanges(ReadOnlySpan<char> line, int start, int end, List<MatchRange> ranges)
    {
        foreach (var match in regex.EnumerateMatches(line, start))
        {
            if (match.Index >= end) return;
            if (match.Length > 0) ranges.Add(new MatchRange(match.Index, match.Length));
        }
    }

    public override void FindMatches(
        ReadOnlySpan<char> text, long firstLineNumber, string path,
        List<SearchHit> hits, int maxHits, CancellationToken cancellationToken)
    {
        var lineNumber = firstLineNumber;
        while (!text.IsEmpty && hits.Count < maxHits)
        {
            if ((lineNumber & CancellationCheckMask) == 0) cancellationToken.ThrowIfCancellationRequested();

            var newline = text.IndexOf('\n');
            var line = (newline < 0 ? text : text[..newline]).TrimEnd('\r');
            foreach (var match in regex.EnumerateMatches(line))
            {
                hits.Add(CreateHit(path, lineNumber, line, match.Index));
                break;
            }

            if (newline < 0) return;
            text = text[(newline + 1)..];
            lineNumber++;
        }
    }
}
