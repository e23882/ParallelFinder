using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using ParallelFinder.Core;

namespace ParallelFinder.App;

/// <summary>標記預覽中的所有符合處。AvalonEdit 只會對可見的行呼叫，因此大檔也不影響速度。</summary>
internal sealed class MatchColorizer : DocumentColorizingTransformer
{
    public MatchHighlighter? Highlighter { get; set; }

    protected override void ColorizeLine(DocumentLine line)
    {
        if (Highlighter is null || line.Length == 0) return;
        foreach (var range in Highlighter.Find(CurrentContext.Document.GetText(line)))
            ChangeLinePart(line.Offset + range.Start, line.Offset + range.End, Highlight);
    }

    private static void Highlight(VisualLineElement element)
    {
        element.TextRunProperties.SetBackgroundBrush(HighlightColors.Background);
        element.TextRunProperties.SetForegroundBrush(HighlightColors.Foreground);
    }
}
