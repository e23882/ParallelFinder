namespace ParallelFinder.Core;

/// <summary>檔案預覽內容。大檔只包含符合行前後的部分。</summary>
/// <param name="FilePath">檔案路徑。</param>
/// <param name="Text">以 <c>\n</c> 分行的內容。</param>
/// <param name="FirstLineNumber">第一行在原始檔案中的行號。</param>
/// <param name="LineCount">內容行數。</param>
/// <param name="HitLine">符合行在 <paramref name="Text"/> 中的位置，從 1 開始；0 代表該行已不存在。</param>
/// <param name="HitColumn">符合處在該行的欄位，從 1 開始。</param>
/// <param name="HasMoreAfter">後面是否還有未載入的內容。</param>
public sealed record FilePreview(
    string FilePath, string Text, long FirstLineNumber, int LineCount, int HitLine, int HitColumn, bool HasMoreAfter)
{
    public long LastLineNumber => FirstLineNumber + LineCount - 1;
    public bool IsPartial => FirstLineNumber > 1 || HasMoreAfter;
}

public static class PreviewLoader
{
    /// <summary>符合行前後各載入的行數上限。</summary>
    public const int MaxLinesPerSide = 1_000;

    /// <summary>符合行前後各載入的字元數上限。</summary>
    private const int MaxCharsPerSide = 5_000_000;

    /// <summary>單行顯示上限，避免 minified 檔案拖慢畫面。</summary>
    private const int MaxLineLength = 5_000;
    private const int LongLineLeadingContext = 1_000;

    /// <exception cref="IOException">檔案無法讀取。</exception>
    /// <exception cref="UnauthorizedAccessException">沒有讀取權限。</exception>
    public static FilePreview Load(string path, long hitLineNumber, int hitColumn, CancellationToken cancellationToken = default)
    {
        var window = new LineWindow(hitLineNumber, hitColumn);
        TextBlockReader.Read(path, skipBinary: false, window.Add, cancellationToken);
        return window.ToPreview(path);
    }

    /// <summary>逐行接收檔案內容，只保留符合行附近的部分。</summary>
    private sealed class LineWindow(long hitLineNumber, int hitColumn)
    {
        private readonly Queue<string> _before = new(); // 包含符合行
        private readonly List<string> _after = [];
        private long _lastBeforeLineNumber;
        private int _beforeChars;
        private int _afterChars;
        private int? _displayColumn;
        private bool _hasMoreAfter;
        private bool _insideLine;

        public bool Add(ReadOnlySpan<char> text, long firstLineNumber)
        {
            var lineNumber = firstLineNumber;
            if (_insideLine)
            {
                // 上一段在行中間被強制切開，略過該行剩下的部分
                var rest = text.IndexOf('\n');
                if (rest < 0) return true;
                text = text[(rest + 1)..];
                lineNumber++;
                _insideLine = false;
            }

            while (!text.IsEmpty)
            {
                var newline = text.IndexOf('\n');
                if (!AddLine(newline < 0 ? text : text[..newline], lineNumber)) return false;
                if (newline < 0)
                {
                    _insideLine = true;
                    return true;
                }
                text = text[(newline + 1)..];
                lineNumber++;
            }
            return true;
        }

        public FilePreview ToPreview(string path) => new(
            path,
            string.Join('\n', _before.Concat(_after)),
            Math.Max(1, _lastBeforeLineNumber - _before.Count + 1),
            _before.Count + _after.Count,
            _lastBeforeLineNumber == hitLineNumber ? _before.Count : 0,
            _displayColumn ?? hitColumn,
            _hasMoreAfter);

        private bool AddLine(ReadOnlySpan<char> line, long lineNumber)
        {
            if (lineNumber < hitLineNumber - MaxLinesPerSide) return true;

            if (lineNumber > hitLineNumber)
            {
                if (_after.Count >= MaxLinesPerSide || _afterChars >= MaxCharsPerSide)
                {
                    _hasMoreAfter = true;
                    return false;
                }
                _after.Add(ToDisplayLine(line, 0));
                _afterChars += _after[^1].Length;
                return true;
            }

            var start = 0;
            if (lineNumber == hitLineNumber && line.Length > MaxLineLength)
                start = Math.Clamp(hitColumn - 1 - LongLineLeadingContext, 0, line.Length - MaxLineLength);
            var display = ToDisplayLine(line, start);
            if (start > 0) _displayColumn = hitColumn - start + 1; // +1 是開頭的省略號

            _before.Enqueue(display);
            _beforeChars += display.Length;
            _lastBeforeLineNumber = lineNumber;
            while (_beforeChars > MaxCharsPerSide && _before.Count > 1) _beforeChars -= _before.Dequeue().Length;
            return true;
        }

        private static string ToDisplayLine(ReadOnlySpan<char> line, int start)
        {
            line = line.TrimEnd('\r');
            start = Math.Min(start, line.Length);
            var length = Math.Min(MaxLineLength, line.Length - start);
            // 行中的 \r 會被編輯器當成換行而使行號錯位，因此換成空白
            var body = line.Slice(start, length).ToString().Replace('\r', ' ').Replace('\0', ' ');
            return (start > 0 ? "…" : "") + body + (start + length < line.Length ? "…" : "");
        }
    }
}
