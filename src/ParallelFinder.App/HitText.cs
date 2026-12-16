using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using ParallelFinder.Core;

namespace ParallelFinder.App;

/// <summary>附加屬性：在 TextBlock 顯示符合的行，並標記符合處。</summary>
public static class HitText
{
    private const int MaxLeadingChars = 60;
    private const int LeadingContext = 30;

    public static readonly DependencyProperty HitProperty = DependencyProperty.RegisterAttached(
        "Hit", typeof(SearchHit), typeof(HitText), new PropertyMetadata(null, OnHitChanged));

    public static SearchHit? GetHit(DependencyObject element) => (SearchHit?)element.GetValue(HitProperty);
    public static void SetHit(DependencyObject element, SearchHit? value) => element.SetValue(HitProperty, value);

    private static void OnHitChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not TextBlock textBlock) return;
        textBlock.Inlines.Clear();
        if (e.NewValue is SearchHit hit) textBlock.Inlines.AddRange(CreateInlines(hit));
    }

    /// <summary>把內容切成一般與標記片段。符合處太靠右時省略開頭，避免被欄寬截掉。</summary>
    internal static IEnumerable<Run> CreateInlines(SearchHit hit)
    {
        var text = hit.LineText;
        var position = 0;
        if (hit.Matches.Count > 0 && hit.Matches[0].Start > MaxLeadingChars)
        {
            position = hit.Matches[0].Start - LeadingContext;
            yield return new Run("…");
        }

        foreach (var match in hit.Matches)
        {
            if (match.Start > position) yield return new Run(text[position..match.Start]);
            yield return new Run(text.Substring(match.Start, match.Length))
            {
                Background = HighlightColors.Background,
                Foreground = HighlightColors.Foreground,
            };
            position = match.End;
        }
        if (position < text.Length) yield return new Run(text[position..]);
    }
}
