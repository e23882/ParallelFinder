using ParallelFinder.Core;

namespace ParallelFinder.App;

/// <summary>搜尋狀態，決定狀態標籤的文字與背景色。</summary>
public enum SearchState { Searching, Completed, Stopped, LimitReached }

/// <summary>狀態列顯示的搜尋統計（某一刻的快照）。</summary>
/// <param name="State">目前狀態。</param>
/// <param name="Note">需要提醒使用者的事項，沒有則為空字串。</param>
public sealed record SearchStats(
    SearchState State, long FilesMatched, long HitsFound, long FilesScanned,
    double MegabytesScanned, double Seconds, long BinaryFilesSkipped, string Note)
{
    private const double BytesPerMegabyte = 1024 * 1024;

    public string Headline => State switch
    {
        SearchState.Searching => "搜尋中…",
        SearchState.Stopped => "已停止",
        SearchState.LimitReached => "已達上限",
        _ => "完成",
    };

    public static SearchStats From(SearchState state, SearchProgress progress, TimeSpan elapsed, string note = "") => new(
        state, progress.FilesMatched, progress.HitsFound, progress.FilesScanned,
        progress.BytesScanned / BytesPerMegabyte, elapsed.TotalSeconds, progress.BinaryFilesSkipped, note);

    /// <summary>完整文字，用於提示與螢幕閱讀器。</summary>
    public override string ToString()
    {
        var text = $"{Headline} {FilesMatched:N0} 個檔案、{HitsFound:N0} 行符合"
            + $"｜已掃描 {FilesScanned:N0} 個檔案（{MegabytesScanned:N1} MB）｜{Seconds:N2} 秒"
            + $"｜略過 {BinaryFilesSkipped:N0} 個二進位檔";
        return Note.Length == 0 ? text : $"{text}｜{Note}";
    }
}
