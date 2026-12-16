using System.Text;
using ParallelFinder.App;
using ParallelFinder.Core;

namespace ParallelFinder.Tests;

public sealed class PreviewTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private SearchHit FindSingle(string query, bool useRegex = false, bool wholeWord = false)
    {
        var hits = new List<SearchHit>();
        var options = new SearchOptions { Query = query, Directory = _temp.Root, UseRegex = useRegex, WholeWord = wholeWord };
        SearchEngine.Run(options, new SearchProgress(), hits.AddRange);
        return Assert.Single(hits);
    }

    private static string[] Marked(SearchHit hit) =>
        [.. hit.Matches.Select(m => hit.LineText.Substring(m.Start, m.Length))];

    [Fact]
    public void Every_match_in_the_line_is_marked_after_indentation_is_trimmed()
    {
        _temp.Write("a.txt", "\t\t權證 Foo foo\tfood  \r\n");
        Assert.Equal(["Foo", "foo", "foo"], Marked(FindSingle("foo")));
        Assert.Equal(["Foo", "foo"], Marked(FindSingle("foo", wholeWord: true)));
        Assert.Equal(["權證 Foo"], Marked(FindSingle(@"^\s+權證 Foo", useRegex: true)));
    }

    [Fact]
    public void Match_in_very_long_line_is_marked_in_the_shortened_text()
    {
        _temp.Write("a.txt", new string('x', 9000) + "needle" + new string('y', 9000) + "needle");
        Assert.Equal(["needle"], Marked(FindSingle("needle")));
    }

    [Fact]
    public void Zero_length_regex_match_lists_the_line_without_marks() =>
        Assert.Empty(MatchHighlighter.Create(
            new SearchOptions { Query = "z*", UseRegex = true, Directory = _temp.Root }).Find("abc"));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Small_file_is_previewed_completely(bool big5)
    {
        var path = _temp.Write("a.txt", "第一行\r\n第二\r行\r\n委託 回報\r\n最後", big5 ? TempDirectory.Big5 : null);
        var preview = PreviewLoader.Load(path, 3, 4);

        Assert.Equal("第一行\n第二 行\n委託 回報\n最後", preview.Text);
        Assert.Equal((1, 4, 3, 4), (preview.FirstLineNumber, preview.LineCount, preview.HitLine, preview.HitColumn));
        Assert.False(preview.IsPartial);
    }

    [Fact]
    public void Large_file_is_previewed_around_the_hit_with_correct_line_numbers()
    {
        var text = new StringBuilder();
        for (var i = 1; i <= 200_000; i++) text.Append("line ").Append(i).Append("\r\n");
        var preview = PreviewLoader.Load(_temp.Write("big.log", text.ToString()), 150_000, 1);

        var lines = preview.Text.Split('\n');
        Assert.Equal("line 150000", lines[preview.HitLine - 1]);
        Assert.Equal($"line {preview.FirstLineNumber}", lines[0]);
        Assert.Equal($"line {preview.LastLineNumber}", lines[^1]);
        Assert.Equal(PreviewLoader.MaxLinesPerSide * 2 + 1, preview.LineCount);
        Assert.True(preview.HasMoreAfter);
    }

    [Fact]
    public void Long_line_is_shortened_and_column_still_points_to_the_match()
    {
        var path = _temp.Write("min.js", new string('x', 50_000) + "needle" + new string('y', 50_000));
        var preview = PreviewLoader.Load(path, 1, 50_001);

        Assert.True(preview.Text.Length < 6000);
        Assert.Equal("needle", preview.Text.Substring(preview.HitColumn - 1, 6));
    }

    [Fact]
    public void Line_that_no_longer_exists_is_reported()
    {
        var preview = PreviewLoader.Load(_temp.Write("a.txt", "one\ntwo\n"), 10, 1);
        Assert.Equal((0, "one\ntwo"), (preview.HitLine, preview.Text));
    }

    [Fact]
    public async Task View_model_loads_preview_for_the_last_selected_hit()
    {
        for (var i = 0; i < 5; i++) _temp.Write($"{i}.txt", $"file {i}\nneedle");
        var viewModel = new MainViewModel { Query = "needle", Directory = _temp.Root };
        await viewModel.SearchAsync();

        foreach (var hit in viewModel.Results) viewModel.SelectedHit = hit;
        await viewModel.PreviewLoading;
        Assert.Equal("file 4\nneedle", viewModel.Preview?.Text);

        File.Delete(viewModel.Results[0].FilePath);
        viewModel.SelectedHit = viewModel.Results[0];
        await viewModel.PreviewLoading;
        Assert.Null(viewModel.Preview);
        Assert.StartsWith("無法預覽", viewModel.PreviewMessage);

        viewModel.SelectedHit = viewModel.Results[1];
        await viewModel.SearchAsync();
        Assert.Null(viewModel.SelectedHit);
        Assert.Null(viewModel.Preview);
    }
}
