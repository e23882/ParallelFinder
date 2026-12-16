using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;

namespace ParallelFinder.App;

/// <summary>行號欄。大檔只載入部分內容，所以行號需要加上起始位移；目前符合的行以粗體顯示。</summary>
internal sealed class PreviewLineNumberMargin : AbstractMargin
{
    private const double RightPadding = 12;
    private const double SizeRatio = 0.88; // 七段數字較高，縮小後上下行才不會相連
    private long _firstLineNumber = 1;
    private int _hitLine;

    private double DigitWidth => CreateText("0", isHit: true).Width;

    public void Update(long firstLineNumber, int hitLine)
    {
        _firstLineNumber = firstLineNumber;
        _hitLine = hitLine;
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var lastLineNumber = _firstLineNumber + (Document?.LineCount ?? 1) - 1;
        var digitCount = lastLineNumber.ToString(CultureInfo.InvariantCulture).Length;
        return new Size(digitCount * DigitWidth + RightPadding, 0);
    }

    protected override void OnTextViewChanged(TextView oldTextView, TextView newTextView)
    {
        if (oldTextView is not null) oldTextView.VisualLinesChanged -= OnVisualLinesChanged;
        base.OnTextViewChanged(oldTextView, newTextView);
        if (newTextView is not null) newTextView.VisualLinesChanged += OnVisualLinesChanged;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (TextView is not { VisualLinesValid: true } textView) return;
        var digitWidth = DigitWidth;
        foreach (var line in textView.VisualLines)
        {
            var documentLine = line.FirstDocumentLine.LineNumber;
            var number = (_firstLineNumber + documentLine - 1).ToString(CultureInfo.InvariantCulture);
            var isHit = documentLine == _hitLine;
            // 對齊基線，行號字型與內文不同時才不會高低不齊
            var baseline = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.Baseline) - textView.VerticalOffset;
            DrawNumber(drawingContext, number, isHit, RenderSize.Width - RightPadding, baseline, digitWidth);
        }
    }

    /// <summary>Digital-7 的「1」特別窄，連續出現時會黏在一起，因此每個數字都佔相同寬度。</summary>
    private void DrawNumber(
        DrawingContext drawingContext, string number, bool isHit, double right, double baseline, double digitWidth)
    {
        for (var i = number.Length - 1; i >= 0; i--, right -= digitWidth)
        {
            var digit = CreateText(number[i].ToString(), isHit);
            drawingContext.DrawText(digit, new Point(right - digit.Width, baseline - digit.Baseline));
        }
    }

    private void OnVisualLinesChanged(object? sender, EventArgs e) => InvalidateVisual();

    private FormattedText CreateText(string text, bool isHit)
    {
        var typeface = new Typeface(
            TryFindResource("NumberFont") as FontFamily ?? (FontFamily)GetValue(TextElement.FontFamilyProperty), FontStyles.Normal,
            isHit ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);
        var foreground = (isHit ? null : TryFindResource("TextFillColorSecondaryBrush") as Brush)
            ?? (Brush)GetValue(TextElement.ForegroundProperty);
        return new FormattedText(
            text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface,
            (double)GetValue(TextElement.FontSizeProperty) * SizeRatio, foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }
}
