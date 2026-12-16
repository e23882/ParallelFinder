using ParallelFinder.Core;

namespace ParallelFinder.App;

/// <summary>結果清單中的檔案標題列，底下接著該檔案的所有符合行。</summary>
/// <param name="FirstHit">該檔案的第一筆結果，點選標題時預覽這一筆。</param>
/// <param name="HitCount">該檔案的結果數量。</param>
public sealed record FileHeader(SearchHit FirstHit, int HitCount)
{
    public string FilePath => FirstHit.FilePath;
    public string FileName => FirstHit.FileName;
    public string DirectoryPrefix => FirstHit.DirectoryPrefix;

    /// <summary>把結果轉成「標題、符合行、符合行…、標題…」的清單。同一檔案的結果必須相鄰。</summary>
    public static IEnumerable<object> ToRows(IReadOnlyList<SearchHit> hits)
    {
        for (var start = 0; start < hits.Count;)
        {
            var end = start + 1;
            while (end < hits.Count && hits[end].FilePath == hits[start].FilePath) end++;

            yield return new FileHeader(hits[start], end - start);
            for (; start < end; start++) yield return hits[start];
        }
    }
}
