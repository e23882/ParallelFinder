using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using ParallelFinder.Core;

namespace ParallelFinder.App;

/// <summary>檔案即時預覽：標記所有符合處，並把選取的那一筆捲到中間。</summary>
public partial class PreviewPane : UserControl
{
    private readonly MatchColorizer _colorizer = new();
    private readonly PreviewLineNumberMargin _lineNumbers = new();

    public event RoutedEventHandler? RevealRequested;
    public event RoutedEventHandler? OpenEditorRequested;

    public PreviewPane()
    {
        InitializeComponent();
        Editor.Options.EnableHyperlinks = false;
        Editor.Options.EnableEmailHyperlinks = false;
        Editor.TextArea.LeftMargins.Add(_lineNumbers);
        Editor.TextArea.TextView.LineTransformers.Add(_colorizer);
    }

    public void Show(FilePreview? preview, MatchHighlighter? highlighter)
    {
        PreviewContent.Visibility = preview is null ? Visibility.Collapsed : Visibility.Visible;
        EmptyState.Visibility = preview is null ? Visibility.Visible : Visibility.Collapsed;
        _colorizer.Highlighter = highlighter;
        Editor.Document = new TextDocument(preview?.Text ?? "");
        _lineNumbers.Update(preview?.FirstLineNumber ?? 1, preview?.HitLine ?? 0);
        if (preview is not { HitLine: > 0 }) return;

        // 等版面配置完成，才知道可視高度
        var document = Editor.Document;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (Editor.Document == document) CenterOn(preview.HitLine, preview.HitColumn);
        });
    }

    private void OnRevealClick(object sender, RoutedEventArgs e) => RevealRequested?.Invoke(this, e);

    private void OnOpenEditorClick(object sender, RoutedEventArgs e) => OpenEditorRequested?.Invoke(this, e);

    private void CenterOn(int line, int column)
    {
        Editor.TextArea.Caret.Position = new ICSharpCode.AvalonEdit.TextViewPosition(line, column);
        Editor.ScrollTo(line, column, VisualYPosition.LineMiddle, Editor.ViewportHeight / 2, minimumScrollFraction: 0);
    }
}
