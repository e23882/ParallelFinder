using ParallelFinder.App;
using ParallelFinder.Core;

namespace ParallelFinder.Tests;

public sealed class AppTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private string SettingsPath => Path.Combine(_temp.Root, "config", "settings.json");

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task View_model_searches_and_sorts_results()
    {
        for (var i = 0; i < 30; i++) _temp.Write($"{i:00}.txt", "x\nneedle\nneedle");
        var viewModel = new MainViewModel { Query = "needle", Directory = _temp.Root };

        await viewModel.SearchAsync();

        Assert.False(viewModel.IsSearching);
        Assert.Equal(60, viewModel.Results.Count);
        Assert.Equal(viewModel.Results.OrderBy(h => h.FilePath).ThenBy(h => h.LineNumber), viewModel.Results);
        Assert.StartsWith("完成", viewModel.Status);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public async Task Status_tells_when_subfolders_were_not_searched(bool includeSubdirectories, int expected)
    {
        _temp.Write("a.txt", "needle");
        _temp.Write(@"sub\b.txt", "needle");
        var viewModel = new MainViewModel
        {
            Query = "needle", Directory = _temp.Root, IncludeSubdirectories = includeSubdirectories,
        };

        await viewModel.SearchAsync();

        Assert.Equal(expected, viewModel.Results.Count);
        Assert.Equal(!includeSubdirectories, viewModel.Status.Contains("未搜尋子資料夾"));
    }

    [Fact]
    public async Task Results_are_grouped_by_file_with_count()
    {
        var a = _temp.Write("a.txt", "needle\nx\nneedle");
        var b = _temp.Write(@"sub\b.txt", "needle");
        var viewModel = new MainViewModel { Query = "needle", Directory = _temp.Root };

        await viewModel.SearchAsync();

        Assert.Equal(
            [$"{a} (2)", "1", "3", $"{b} (1)", "1"],
            viewModel.Rows.Select(row => row is FileHeader h ? $"{h.FilePath} ({h.HitCount})" : $"{((SearchHit)row).LineNumber}"));

        viewModel.SelectedRow = viewModel.Rows[3];
        Assert.Equal(b, viewModel.SelectedHit?.FilePath);
        viewModel.SelectedRow = viewModel.Rows[2];
        Assert.Equal((a, 3), (viewModel.SelectedHit!.FilePath, viewModel.SelectedHit.LineNumber));
    }

    [Fact]
    public async Task View_model_shows_message_for_invalid_input()
    {
        var viewModel = new MainViewModel { Query = "(", UseRegex = true, Directory = _temp.Root };
        await viewModel.SearchAsync();
        Assert.Contains("正規表示式", viewModel.Status);
        Assert.False(viewModel.IsSearching);
    }

    [Fact]
    public async Task Log_files_are_excluded_by_default_settings()
    {
        _temp.Write("a.txt", "needle");
        _temp.Write("b.log", "needle");
        var viewModel = new MainViewModel();
        viewModel.Apply(new AppSettings { Directory = _temp.Root });
        viewModel.Query = "needle";

        await viewModel.SearchAsync();

        Assert.EndsWith("a.txt", Assert.Single(viewModel.Results).FilePath);
        Assert.Equal("*.log", viewModel.ToSettings().ExcludedFiles);
    }

    [Fact]
    public void Settings_round_trip()
    {
        var settings = new AppSettings { Directory = @"D:\資料", FilePatterns = "*.log", CaseSensitive = true };
        settings.Save(SettingsPath);
        Assert.Equal(settings, AppSettings.Load(SettingsPath));
    }

    [Fact]
    public void Corrupt_or_missing_settings_fall_back_to_defaults()
    {
        Assert.Equal(new AppSettings(), AppSettings.Load(SettingsPath));
        _temp.Write(@"config\settings.json", "{ broken");
        Assert.Equal(new AppSettings(), AppSettings.Load(SettingsPath));
    }
}
