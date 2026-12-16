using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using ParallelFinder.Core;

namespace ParallelFinder.App;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(33);

    /// <summary>每次更新最多花在加入清單的時間，確保結果很多時畫面仍然流暢。</summary>
    private static readonly TimeSpan RowBudget = TimeSpan.FromMilliseconds(8);

    private const string PreviewHint = "點選左側的搜尋結果，即可在這裡預覽檔案。";
    private CancellationTokenSource? _cancellation;
    private CancellationTokenSource? _previewCancellation;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Query { get; set => Set(ref field, value); } = "";
    public string Directory { get; set => Set(ref field, value); } = "";
    public string FilePatterns { get; set => Set(ref field, value); } = "";
    public string ExcludedFiles { get; set => Set(ref field, value); } = "";
    public string ExcludedDirectories { get; set => Set(ref field, value); } = "";
    public bool CaseSensitive { get; set => Set(ref field, value); }
    public bool WholeWord { get; set => Set(ref field, value); }
    public bool UseRegex { get; set => Set(ref field, value); }
    public bool IncludeSubdirectories { get; set => Set(ref field, value); } = true;
    public bool SkipBinaryFiles { get; set => Set(ref field, value); } = true;
    public int Threads { get; set => Set(ref field, value); } = Environment.ProcessorCount;

    public IReadOnlyList<int> ThreadChoices { get; } =
        [.. new[] { 1, 2, 4, 8, 16, 32, 64, Environment.ProcessorCount }.Distinct().Order()];

    /// <summary>排序後的所有結果，搜尋結束後才有內容。</summary>
    public IReadOnlyList<SearchHit> Results { get; private set => Set(ref field, value); } = [];
    /// <summary>畫面上的清單，由 <see cref="FileHeader"/> 與 <see cref="SearchHit"/> 組成。</summary>
    public ObservableCollection<object> Rows { get; private set => Set(ref field, value); } = [];

    public IReadOnlyList<SearchError> Errors { get; private set => Set(ref field, value); } = [];
    /// <summary>清單中選取的列。選取檔案標題時，預覽該檔案的第一筆結果。</summary>
    public object? SelectedRow
    {
        get;
        set
        {
            Set(ref field, value);
            SelectedHit = value is FileHeader header ? header.FirstHit : value as SearchHit;
        }
    }

    /// <summary>要預覽的結果。設定後會在背景載入預覽。</summary>
    public SearchHit? SelectedHit
    {
        get;
        set
        {
            if (ReferenceEquals(field, value)) return;
            Set(ref field, value);
            PreviewLoading = LoadPreviewAsync(value);
        }
    }

    public FilePreview? Preview { get; private set => Set(ref field, value); }
    public string PreviewMessage { get; private set => Set(ref field, value); } = PreviewHint;

    /// <summary>產生目前結果所用的條件。不受之後修改輸入欄位影響。</summary>
    public MatchHighlighter? Highlighter { get; private set; }

    /// <summary>進行中的預覽載入工作。</summary>
    public Task PreviewLoading { get; private set; } = Task.CompletedTask;

    public bool IsSearching { get; private set => Set(ref field, value); }
    /// <summary>狀態列文字。有 <see cref="Stats"/> 時為其完整內容。</summary>
    public string Status { get; private set => Set(ref field, value); } = "輸入搜尋內容與目錄，按 Enter 開始。";

    /// <summary>搜尋統計；顯示一般訊息時為 null。</summary>
    public SearchStats? Stats { get; private set => Set(ref field, value); }

    public void ShowMessage(string message)
    {
        Stats = null;
        Status = message;
    }

    private void ShowStats(SearchStats stats)
    {
        Stats = stats;
        Status = stats.ToString();
    }

    public void Cancel() => _cancellation?.Cancel();

    public async Task SearchAsync()
    {
        if (IsSearching) return;

        using var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        IsSearching = true;
        SelectedRow = null;
        Results = [];
        Rows = [];
        Errors = [];

        var options = CreateOptions();
        var progress = new SearchProgress();
        var pending = new ConcurrentQueue<IReadOnlyList<SearchHit>>();
        var found = new List<SearchHit>();
        var stopwatch = Stopwatch.StartNew();

        // 使用 UI 執行緒的計時器，更新頻率才不受搜尋執行緒影響
        var refresh = new DispatcherTimer(DispatcherPriority.Render) { Interval = RefreshInterval };
        var waitingRows = new Queue<object>();
        refresh.Tick += (_, _) =>
        {
            ShowPending(pending, waitingRows);
            ShowStats(SearchStats.From(SearchState.Searching, progress, stopwatch.Elapsed));
        };
        ShowStats(SearchStats.From(SearchState.Searching, progress, TimeSpan.Zero));
        refresh.Start();
        try
        {
            Highlighter = MatchHighlighter.Create(options);
            void Collect(IReadOnlyList<SearchHit> hits) // 由引擎保證不會同時呼叫
            {
                found.AddRange(hits);
                pending.Enqueue(hits);
            }

            var search = Task.Run(() => SearchEngine.Run(options, progress, Collect, cancellation.Token));
            var outcome = await search;
            stopwatch.Stop();
            refresh.Stop();

            // 結果可能多達十萬筆，排序與分組在背景進行
            var (sorted, rows) = await Task.Run(() => Arrange(found));
            var selected = SelectedRow; // 更換清單會清掉選取，排序後要還原
            Results = sorted;
            Rows = new ObservableCollection<object>(rows);
            SelectedRow = selected;
            ShowStats(DescribeFinished(outcome, options, progress, stopwatch.Elapsed));
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            ShowMessage(ex.Message);
        }
        catch (Exception ex)
        {
            Trace.TraceError(ex.ToString());
            ShowMessage($"搜尋失敗：{ex.Message}");
        }
        finally
        {
            refresh.Stop();
            Errors = progress.Errors;
            _cancellation = null;
            IsSearching = false;
        }
    }

    private async Task LoadPreviewAsync(SearchHit? hit)
    {
        _previewCancellation?.Cancel(); // 快速切換項目時，只載入最後一個
        _previewCancellation = null;
        if (hit is null)
        {
            Preview = null;
            PreviewMessage = PreviewHint;
            return;
        }

        using var cancellation = new CancellationTokenSource();
        _previewCancellation = cancellation;
        try
        {
            var preview = await Task.Run(
                () => PreviewLoader.Load(hit.FilePath, hit.LineNumber, hit.Column, cancellation.Token), cancellation.Token);
            if (cancellation.IsCancellationRequested) return;
            PreviewMessage = DescribePreview(preview, hit);
            Preview = preview;
        }
        catch (OperationCanceledException)
        {
            // 已改選其他項目，由新的載入工作更新畫面
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (cancellation.IsCancellationRequested) return;
            Preview = null;
            PreviewMessage = $"無法預覽：{ex.Message}";
        }
        finally
        {
            if (_previewCancellation == cancellation) _previewCancellation = null;
        }
    }

    private static string DescribePreview(FilePreview preview, SearchHit hit)
    {
        var text = $"第 {hit.LineNumber:N0} 行";
        if (preview.HitLine == 0) text += "（檔案已變更，找不到這一行）";
        return preview.IsPartial
            ? $"{text}｜檔案較大，僅顯示第 {preview.FirstLineNumber:N0}–{preview.LastLineNumber:N0} 行"
            : text;
    }

    public void Apply(AppSettings settings)
    {
        Directory = settings.Directory;
        FilePatterns = settings.FilePatterns;
        ExcludedFiles = settings.ExcludedFiles;
        ExcludedDirectories = settings.ExcludedDirectories;
        CaseSensitive = settings.CaseSensitive;
        WholeWord = settings.WholeWord;
        UseRegex = settings.UseRegex;
        IncludeSubdirectories = settings.IncludeSubdirectories;
        SkipBinaryFiles = settings.SkipBinaryFiles;
        Threads = ThreadChoices.Contains(settings.Threads) ? settings.Threads : Environment.ProcessorCount;
    }

    public AppSettings ToSettings() => new()
    {
        Directory = Directory,
        FilePatterns = FilePatterns,
        ExcludedFiles = ExcludedFiles,
        ExcludedDirectories = ExcludedDirectories,
        CaseSensitive = CaseSensitive,
        WholeWord = WholeWord,
        UseRegex = UseRegex,
        IncludeSubdirectories = IncludeSubdirectories,
        SkipBinaryFiles = SkipBinaryFiles,
        Threads = Threads,
    };

    private SearchOptions CreateOptions() => new()
    {
        Query = Query,
        Directory = Directory.Trim().Trim('"'), // 檔案總管「複製路徑」會帶引號
        FilePatterns = FilePatterns,
        ExcludedFiles = ExcludedFiles,
        ExcludedDirectories = ExcludedDirectories,
        CaseSensitive = CaseSensitive,
        WholeWord = WholeWord,
        UseRegex = UseRegex,
        IncludeSubdirectories = IncludeSubdirectories,
        SkipBinaryFiles = SkipBinaryFiles,
        MaxDegreeOfParallelism = Threads,
    };

    /// <summary>把新結果加入清單，直到用完時間額度；剩下的留到下次更新。</summary>
    private void ShowPending(ConcurrentQueue<IReadOnlyList<SearchHit>> pending, Queue<object> waitingRows)
    {
        var started = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(started) < RowBudget)
        {
            if (waitingRows.TryDequeue(out var row)) Rows.Add(row);
            else if (pending.TryDequeue(out var hits)) foreach (var next in FileHeader.ToRows(hits)) waitingRows.Enqueue(next);
            else return;
        }
    }

    private static (IReadOnlyList<SearchHit> Sorted, List<object> Rows) Arrange(IEnumerable<SearchHit> hits)
    {
        var sorted = hits.OrderBy(h => h.FilePath, StringComparer.CurrentCultureIgnoreCase).ThenBy(h => h.LineNumber).ToList();
        return (sorted, [.. FileHeader.ToRows(sorted)]);
    }

    /// <summary>標題一律用短字，狀態列才不會在搜尋結束時整排移動；細節放在備註。</summary>
    private static SearchStats DescribeFinished(
        SearchOutcome outcome, SearchOptions options, SearchProgress progress, TimeSpan elapsed)
    {
        var (state, incomplete) = outcome switch
        {
            SearchOutcome.Cancelled => (SearchState.Stopped, "結果不完整"),
            SearchOutcome.HitLimitReached => (SearchState.LimitReached, $"結果不完整（最多 {options.MaxHits:N0} 行）"),
            _ => (SearchState.Completed, ""),
        };
        string[] notes = [incomplete, options.IncludeSubdirectories ? "" : "未搜尋子資料夾"];
        return SearchStats.From(state, progress, elapsed, string.Join("、", notes.Where(n => n.Length > 0)));
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
