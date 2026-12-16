using System.Text;
using ParallelFinder.Core;

namespace ParallelFinder.Tests;

public sealed class SearchEngineTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly SearchProgress _progress = new();
    private SearchOutcome _outcome;

    public void Dispose() => _temp.Dispose();

    private SearchOptions Options(string query) => new() { Query = query, Directory = _temp.Root };

    private List<SearchHit> Run(SearchOptions options, CancellationToken token = default)
    {
        var hits = new List<SearchHit>();
        _outcome = SearchEngine.Run(options, _progress, hits.AddRange, token);
        return [.. hits.OrderBy(h => h.FilePath, StringComparer.Ordinal).ThenBy(h => h.LineNumber)];
    }

    [Fact]
    public void Finds_absolute_path_line_and_column_in_nested_directories()
    {
        var a = _temp.Write("a.txt", "one\r\ntwo needle\r\nthree\r\nneedle needle\r\n");
        var b = _temp.Write(@"x\y\b.txt", "needle");

        var hits = Run(Options("needle"));

        Assert.Equal(
            [new(a, 2, 5, "two needle"), new(a, 4, 1, "needle needle"), new(b, 1, 1, "needle")], hits);
        Assert.Equal(SearchOutcome.Completed, _outcome);
        Assert.Equal(2, _progress.FilesMatched);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void Case_sensitivity(bool caseSensitive, int expected)
    {
        _temp.Write("a.txt", "Needle\nneedle\n");
        Assert.Equal(expected, Run(Options("needle") with { CaseSensitive = caseSensitive }).Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Whole_word(bool useRegex)
    {
        _temp.Write("a.txt", "cats\nconcat\nmy_cat\nconcat cat\n(cat)");
        var hits = Run(Options("cat") with { WholeWord = true, UseRegex = useRegex });
        Assert.Equal([4, 5], hits.Select(h => h.LineNumber));
        Assert.Equal(8, hits[0].Column);
    }

    [Fact]
    public void Regex_anchors_apply_to_each_line_and_ignore_carriage_return()
    {
        _temp.Write("a.txt", "id=12\r\nxid=3\r\nid=45\r\nid=\r\n");
        Assert.Equal([1, 3], Run(Options(@"^id=\d+$") with { UseRegex = true }).Select(h => h.LineNumber));
    }

    public static TheoryData<string> Encodings => ["utf-8", "utf-8-bom", "big5", "utf-16", "utf-16BE", "utf-32"];

    [Theory]
    [MemberData(nameof(Encodings))]
    public void Finds_chinese_in_every_supported_encoding(string name)
    {
        Encoding encoding = name switch
        {
            "utf-8" => new UTF8Encoding(false),
            "utf-8-bom" => new UTF8Encoding(true),
            "big5" => TempDirectory.Big5,
            _ => Encoding.GetEncoding(name),
        };
        var path = _temp.Write("a.txt", "權證報價\r\n第二行 許功蓋 委託\r\n", encoding);

        Assert.Equal([new(path, 1, 1, "權證報價")], Run(Options("權證")));
        Assert.Equal([new(path, 2, 5, "第二行 許功蓋 委託")], Run(Options("許功蓋")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Multi_block_file_keeps_correct_line_numbers(bool big5)
    {
        // 前段全英文、後段才出現中文，且總長跨越多個 1 MB 區塊
        const int lineCount = 120_000;
        var content = new StringBuilder();
        for (var i = 1; i <= lineCount; i++)
            content.Append(i % 50_000 == 0 ? "成交回報\r\n" : "plain ascii filler line 0123456789\r\n");
        _temp.Write("big.log", content.ToString(), big5 ? TempDirectory.Big5 : null);

        Assert.Equal([50_000, 100_000], Run(Options("成交回報")).Select(h => h.LineNumber));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Line_longer_than_buffer_is_still_searched(bool bom)
    {
        var padding = new string('x', 3_000_000);
        _temp.Write("min.js", $"first\n{padding}needle{padding}\nneedle", new UTF8Encoding(bom));
        _temp.Write("single.js", $"{padding}needle", new UTF8Encoding(bom));

        var hits = Run(Options("needle"));

        Assert.Equal([(2L, 3_000_001), (3L, 1), (1L, 3_000_001)], hits.Select(h => (h.LineNumber, h.Column)));
        Assert.All(hits, h => Assert.Contains("needle", h.LineText));
        Assert.All(hits, h => Assert.True(h.LineText.Length <= 302));
    }

    [Fact]
    public void Utf8_file_with_corrupt_bytes_is_not_mistaken_for_big5()
    {
        _temp.WriteBytes("a.txt", [.. "權證\n報價\n"u8, 0xFF, (byte)'\n', .. "委託"u8]);
        Assert.Equal(4, Assert.Single(Run(Options("委託"))).LineNumber);
    }

    [Fact]
    public void Known_binary_types_are_skipped_without_opening()
    {
        var dll = _temp.Write("a.DLL", "needle");
        _temp.Write("b.xls", "needle"); // 可能其實是文字，仍要看內容
        using (File.Open(dll, FileMode.Open, FileAccess.Read, FileShare.None)) // 若嘗試開啟就會出錯
            Assert.EndsWith("b.xls", Assert.Single(Run(Options("needle"))).FilePath);

        Assert.Equal((1, 0), (_progress.BinaryFilesSkipped, _progress.ErrorCount));
        Assert.Equal(2, Run(Options("needle") with { SkipBinaryFiles = false }).Count);
    }

    [Fact]
    public void Binary_files_are_skipped_by_default_and_counted()
    {
        _temp.WriteBytes("a.bin", [0, 1, 2, .. "needle"u8]);
        Assert.Empty(Run(Options("needle")));
        Assert.Equal(1, _progress.BinaryFilesSkipped);
        Assert.Single(Run(Options("needle") with { SkipBinaryFiles = false }));
    }

    [Theory]
    [InlineData("", "", true, 4)]
    [InlineData("*.cs", "", true, 2)]
    [InlineData("*.cs; *.TXT", "", true, 3)]
    [InlineData("", "skip", true, 3)]
    [InlineData("", "", false, 2)]
    [InlineData("*.*", "", true, 4)]
    public void File_and_directory_filters(string patterns, string excluded, bool recursive, int expected)
    {
        _temp.Write("a.cs", "needle");
        _temp.Write("noextension", "needle");
        _temp.Write(@"sub\b.txt", "needle");
        _temp.Write(@"sub\skip\c.cs", "needle");

        Assert.Equal(expected, Run(Options("needle") with
        {
            FilePatterns = patterns, ExcludedDirectories = excluded, IncludeSubdirectories = recursive,
        }).Count);
    }

    [Theory]
    [InlineData("", "*.log", 2)]
    [InlineData("", "*.log; *.TMP", 1)]
    [InlineData("", "*.log|*.TMP", 1)]
    [InlineData("", " *.log | *.tmp ; *.txt |", 0)]
    [InlineData("*.log;*.txt", "*.log", 1)]
    [InlineData("", "", 4)]
    public void Excluded_files_are_not_searched(string patterns, string excludedFiles, int expected)
    {
        _temp.Write("a.txt", "needle");
        _temp.Write("b.LOG", "needle");
        _temp.Write("c.tmp", "needle");
        _temp.Write(@"sub.log\d.log", "needle");

        Assert.Equal(expected, Run(Options("needle") with { FilePatterns = patterns, ExcludedFiles = excludedFiles }).Count);
    }

    [Fact]
    public void Locked_file_is_reported_and_does_not_stop_the_search()
    {
        var locked = _temp.Write("locked.txt", "needle");
        _temp.Write("ok.txt", "needle");
        using var _ = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Single(Run(Options("needle")));
        Assert.Equal(locked, Assert.Single(_progress.Errors).Path);
    }

    [Fact]
    public void File_being_written_by_another_process_can_be_searched()
    {
        var path = _temp.Write("live.log", "needle\n");
        using var _ = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
        Assert.Single(Run(Options("needle")));
    }

    [Fact]
    public void Stops_exactly_at_hit_limit()
    {
        for (var i = 0; i < 20; i++) _temp.Write($"{i}.txt", "needle\nneedle\nneedle\n");
        Assert.Equal(10, Run(Options("needle") with { MaxHits = 10 }).Count);
        Assert.Equal(SearchOutcome.HitLimitReached, _outcome);
    }

    [Fact]
    public void Cancelled_search_reports_cancelled()
    {
        _temp.Write("a.txt", "needle");
        Run(Options("needle"), new CancellationToken(canceled: true));
        Assert.Equal(SearchOutcome.Cancelled, _outcome);
    }

    [Fact]
    public void Parallel_result_equals_sequential_result()
    {
        for (var i = 0; i < 500; i++)
            _temp.Write($@"d{i % 17}\{i}.txt", string.Concat(Enumerable.Range(0, i).Select(n => n % 7 == 0 ? "needle\n" : "hay\n")));

        var sequential = Run(Options("needle") with { MaxDegreeOfParallelism = 1 });
        var parallel = Run(Options("needle") with { MaxDegreeOfParallelism = 16 });

        Assert.NotEmpty(sequential);
        Assert.Equal(sequential, parallel);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("a\nb", false)]
    [InlineData("(", true)]
    public void Invalid_query_is_rejected(string query, bool useRegex) =>
        Assert.Throws<ArgumentException>(() => Run(Options(query) with { UseRegex = useRegex }));

    [Fact]
    public void Missing_directory_is_rejected() =>
        Assert.Throws<DirectoryNotFoundException>(() => Run(Options("x") with { Directory = Path.Combine(_temp.Root, "none") }));
}
