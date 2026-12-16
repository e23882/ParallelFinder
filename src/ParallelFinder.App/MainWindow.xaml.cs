using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using ParallelFinder.Core;

namespace ParallelFinder.App;

public partial class MainWindow : Window
{
    private const int MaxErrorsShown = 30;
    private const double PaddedBorder = 4; // SM_CXPADDEDBORDER
    private const string MaximizeGlyph = "\uE922";
    private const string RestoreGlyph = "\uE923";
    private readonly MainViewModel _viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        _viewModel.Apply(AppSettings.Load(AppSettings.DefaultPath));
        DataContext = _viewModel;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Loaded += (_, _) => QueryBox.Focus();
    }

    /// <summary>自訂標題列的視窗最大化時，邊緣會超出螢幕，需內縮補回。</summary>
    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        var isMaximized = WindowState == WindowState.Maximized;
        MaximizeButton.Content = isMaximized ? RestoreGlyph : MaximizeGlyph;
        MaximizeButton.ToolTip = isMaximized ? "還原" : "最大化";
        var border = SystemParameters.WindowResizeBorderThickness;
        RootGrid.Margin = isMaximized
            ? new Thickness(border.Left + PaddedBorder, border.Top + PaddedBorder, border.Right + PaddedBorder, border.Bottom + PaddedBorder)
            : default;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _viewModel.Cancel();
        _viewModel.ToSettings().Save(AppSettings.DefaultPath);
        base.OnClosing(e);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Preview)) PreviewPane.Show(_viewModel.Preview, _viewModel.Highlighter);
    }

    private void OnMouseMoved(object sender, MouseEventArgs e) => Backdrop.MoveGlow(e.GetPosition(Backdrop));

    private void OnMouseLeft(object sender, MouseEventArgs e) => Backdrop.HideGlow();

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void OnMaximizeClick(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

    private async void OnSearchClick(object sender, RoutedEventArgs e) => await _viewModel.SearchAsync();

    private void OnStopClick(object sender, RoutedEventArgs e) => _viewModel.Cancel();

    private async void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await _viewModel.SearchAsync();
    }

    private void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "選擇要搜尋的目錄" };
        if (Directory.Exists(_viewModel.Directory)) dialog.InitialDirectory = _viewModel.Directory;
        if (dialog.ShowDialog(this) == true) _viewModel.Directory = dialog.FolderName;
    }

    private void OnItemDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) RevealSelected();
    }

    /// <summary>右鍵先選取該列，選單才會作用在滑鼠所指的項目。</summary>
    private void OnItemRightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is ListBoxItem { IsSelected: false } item) ResultList.SelectedItem = item.DataContext;
    }

    private void OnListPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e is { Key: Key.C, KeyboardDevice.Modifiers: ModifierKeys.Control })
        {
            e.Handled = true;
            CopySelectedHits();
            return;
        }
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        if (Keyboard.Modifiers == ModifierKeys.Control) OpenSelectedInEditor();
        else RevealSelected();
    }

    private void OnRevealClick(object sender, RoutedEventArgs e) => RevealSelected();

    private void OnOpenEditorClick(object sender, RoutedEventArgs e) => OpenSelectedInEditor();

    private void OnCopyPathClick(object sender, RoutedEventArgs e)
    {
        CopyLines(GetSelectedRows().Select(row => row is FileHeader header ? header.FilePath : ((SearchHit)row).FilePath).Distinct());
    }

    private void OnCopyHitsClick(object sender, RoutedEventArgs e) => CopySelectedHits();

    /// <summary>有選取結果時複製「路徑、行號、內容」；只選取檔案標題時複製「路徑 (數量)」。</summary>
    private void CopySelectedHits()
    {
        var rows = GetSelectedRows();
        var hits = rows.OfType<SearchHit>().Select(h => $"{h.FilePath}\t{h.LineNumber}\t{h.LineText}").ToList();
        CopyLines(hits.Count > 0 ? hits : rows.OfType<FileHeader>().Select(h => $"{h.FilePath} ({h.HitCount})"));
    }

    /// <summary>依畫面順序取得選取的列（SelectedItems 是依點選順序）。</summary>
    private List<object> GetSelectedRows()
    {
        var selected = ResultList.SelectedItems.Cast<object>().ToHashSet();
        return [.. _viewModel.Rows.Where(selected.Contains)];
    }

    private void CopyLines(IEnumerable<string> lines)
    {
        var text = string.Join(Environment.NewLine, lines);
        if (text.Length > 0) TryRun(() => Clipboard.SetText(text));
    }

    private void RevealSelected()
    {
        if (_viewModel.SelectedHit is { } hit) TryRun(() => ShellLauncher.RevealInExplorer(hit.FilePath));
    }

    private void OpenSelectedInEditor()
    {
        if (_viewModel.SelectedHit is { } hit)
            TryRun(() => ShellLauncher.OpenInNotepadPlusPlus(hit.FilePath, hit.LineNumber, hit.Column));
    }

    private void OnErrorsClick(object sender, RoutedEventArgs e)
    {
        var errors = _viewModel.Errors;
        var lines = errors.Take(MaxErrorsShown).Select(error => $"{error.Path}\n    {error.Message}");
        var more = errors.Count > MaxErrorsShown ? $"\n\n…以及其他 {errors.Count - MaxErrorsShown:N0} 個" : "";
        MessageBox.Show(this, string.Join("\n", lines) + more, "無法讀取的項目", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // 使用 Preview 事件，否則拖到 TextBox 上時會被 TextBox 自己攔截
    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } paths) return;
        _viewModel.Directory = Directory.Exists(paths[0]) ? paths[0] : Path.GetDirectoryName(paths[0]) ?? "";
        e.Handled = true;
    }

    private void TryRun(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (ex is IOException or ExternalException)
        {
            _viewModel.ShowMessage($"操作失敗：{ex.Message}");
        }
    }
}
