using System.Collections.Concurrent;

namespace ParallelFinder.Core;

/// <summary>一次搜尋的所有條件。</summary>
public sealed record SearchOptions
{
    public const int DefaultMaxHits = 100_000;

    public required string Query { get; init; }
    public required string Directory { get; init; }

    /// <summary>檔名篩選，以 | 或分號分隔，例如 <c>*.cs|*.xaml</c>。空白代表所有檔案。</summary>
    public string FilePatterns { get; init; } = "";

    /// <summary>要略過的檔名，以 | 或分號分隔，例如 <c>*.log|*.tmp</c>。優先於 <see cref="FilePatterns"/>。</summary>
    public string ExcludedFiles { get; init; } = "";

    /// <summary>要略過的資料夾名稱，以 | 或分號分隔，例如 <c>.git|node_modules</c>。</summary>
    public string ExcludedDirectories { get; init; } = "";

    public bool CaseSensitive { get; init; }
    public bool WholeWord { get; init; }
    public bool UseRegex { get; init; }
    public bool IncludeSubdirectories { get; init; } = true;
    public bool SkipBinaryFiles { get; init; } = true;
    public int MaxDegreeOfParallelism { get; init; } = Environment.ProcessorCount;
    public int MaxHits { get; init; } = DefaultMaxHits;
}

/// <summary>文字中的一段範圍，從 0 開始。</summary>
public readonly record struct MatchRange(int Start, int Length)
{
    public int End => Start + Length;
}

/// <summary>一筆符合的行。行號與欄位皆從 1 開始。</summary>
public sealed record SearchHit(string FilePath, long LineNumber, int Column, string LineText)
{
    public string FileName => Path.GetFileName(FilePath);

    /// <summary>所在目錄，包含結尾的分隔符號。</summary>
    public string DirectoryPrefix => FilePath[..^FileName.Length];

    /// <summary>符合處在 <see cref="LineText"/> 中的範圍，供畫面標記使用。</summary>
    public IReadOnlyList<MatchRange> Matches { get; init; } = [];

    // Matches 可由其他欄位推得，不納入比較（集合在 record 中預設是比較參考）
    public bool Equals(SearchHit? other) =>
        other is not null && LineNumber == other.LineNumber && Column == other.Column
        && FilePath == other.FilePath && LineText == other.LineText;

    public override int GetHashCode() => HashCode.Combine(FilePath, LineNumber, Column);
}

/// <summary>無法讀取的檔案或目錄。</summary>
public sealed record SearchError(string Path, string Message);

public enum SearchOutcome { Completed, Cancelled, HitLimitReached }

/// <summary>搜尋進度。由背景執行緒累加，UI 可隨時讀取。</summary>
public sealed class SearchProgress
{
    private readonly ConcurrentQueue<SearchError> _errors = new();
    private long _filesScanned;
    private long _filesMatched;
    private long _binaryFilesSkipped;
    private long _bytesScanned;
    private long _hitsFound;

    public long FilesScanned => Interlocked.Read(ref _filesScanned);
    public long FilesMatched => Interlocked.Read(ref _filesMatched);
    public long BinaryFilesSkipped => Interlocked.Read(ref _binaryFilesSkipped);
    public long BytesScanned => Interlocked.Read(ref _bytesScanned);
    public long HitsFound => Interlocked.Read(ref _hitsFound);
    public int ErrorCount => _errors.Count;
    public IReadOnlyList<SearchError> Errors => _errors.ToArray();

    internal void AddScanned(long bytes)
    {
        Interlocked.Increment(ref _filesScanned);
        Interlocked.Add(ref _bytesScanned, bytes);
    }

    internal void AddMatchedFile(int hitCount)
    {
        Interlocked.Increment(ref _filesMatched);
        Interlocked.Add(ref _hitsFound, hitCount);
    }

    internal void AddBinarySkipped() => Interlocked.Increment(ref _binaryFilesSkipped);
    internal void AddError(string path, string message) => _errors.Enqueue(new SearchError(path, message));
}
