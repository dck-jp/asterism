using Asterism.Controls;
using Asterism.Models;
using Asterism.Services;
using Asterism.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using SkiaSharp;

namespace Asterism.Views;

public partial class MainWindow : Window, IAppShell
{
    readonly MainWindowViewModel _vm;
    HeatmapDocument? _document;
    WriteableBitmap? _colorBar;
    RawDataWindow? _raw;

    public MainWindow()
        : this(new MainWindowViewModel(new AppConfig()))
    {
    }

    public MainWindow(MainWindowViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Wire();
    }

    public async Task<string?> PickOpenFileAsync()
    {
        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "ファイルを開く",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("テキスト") { Patterns = ["*.txt", "*.csv", "*.tsv"] },
                new FilePickerFileType("すべてのファイル") { Patterns = ["*.*"] },
            ],
        });
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    public async Task<string?> PickFolderAsync()
    {
        IReadOnlyList<IStorageFolder> folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "フォルダを開く",
            AllowMultiple = false,
        });
        return folders.Count == 0 ? null : folders[0].TryGetLocalPath();
    }

    public async Task<string?> PickSaveAsync(string title, string suggestedName, string extension)
    {
        IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = extension,
            FileTypeChoices = [new FilePickerFileType(extension) { Patterns = ["*." + extension] }],
        });
        return file?.TryGetLocalPath();
    }

    public async Task AlertAsync(string message)
    {
        var dialog = new AlertWindow(message);
        await dialog.ShowDialog(this);
    }

    public async Task SetClipboardTextAsync(string text)
    {
        if (OperatingSystem.IsWindows())
        {
            WindowsClipboard.SetText(text);
            return;
        }

        if (Clipboard != null)
            await Clipboard.SetTextAsync(text);
    }

    public async Task SetClipboardImageAsync(SKBitmap bitmap)
    {
        if (OperatingSystem.IsWindows())
        {
            WindowsClipboard.SetImage(bitmap);
            return;
        }

        if (Clipboard != null)
            await Clipboard.SetTextAsync("この環境では画像のクリップボードコピーに対応していません。");
    }

    public async Task<bool> EditConfigAsync(ConfigViewModel editor)
    {
        var window = new ConfigWindow(editor);
        object? result = await window.ShowDialog<object?>(this);
        return result is true;
    }

    public void ShowAbout()
    {
        var window = new AboutWindow();
        _ = window.ShowDialog(this);
    }

    public void ShowRaw(HeatmapDocument document)
    {
        RawDataViewModel raw = RawDataViewModel.Create(document);
        if (_raw == null)
        {
            _raw = new RawDataWindow();
            _raw.Closed += (_, _) => _raw = null;
            _raw.Show(this);
        }

        _raw.DataContext = raw;
        _raw.Activate();
    }

    public void CloseRaw()
    {
        if (_raw == null)
            return;
        RawDataWindow window = _raw;
        _raw = null;
        window.Close();
    }

    public void ShowDocument(HeatmapDocument? document)
    {
        _document = document;
        Heatmap.SetDocument(document);
    }

    public void ShowBitmap(SKBitmap? bitmap)
    {
        if (bitmap == null)
            Heatmap.ClearBitmap();
        else
            Heatmap.SetBitmap(bitmap);
    }

    public void ShowColorBar(SKBitmap? bitmap)
    {
        if (bitmap == null)
        {
            WriteableBitmap? current = _colorBar;
            _colorBar = null;
            ColorBarImage.Source = null;
            Heatmap.RetireBitmap(current);
            return;
        }

        WriteableBitmap next = PixelBuffer.Copy(_colorBar, bitmap);
        WriteableBitmap? previous = ReferenceEquals(next, _colorBar) ? null : _colorBar;
        _colorBar = next;
        ColorBarImage.Source = _colorBar;
        Heatmap.RetireBitmap(previous);
    }

    public void ShowSelection(int x, int y) => Heatmap.SetSelection(x, y);

    public void RefreshProfiles()
    {
        XGraph.LegendTitle = "Horizontal profile";
        YGraph.LegendTitle = "Vertical profile";

        HeatmapDocument? doc = _document;
        if (doc == null || doc.Width <= 0 || doc.Height <= 0)
        {
            XGraph.Clear();
            YGraph.Clear();
            _vm.UpdateScales(true, double.NaN, double.NaN);
            _vm.UpdateScales(false, double.NaN, double.NaN);
            return;
        }

        Rect rect = Heatmap.ContentRect;
        XGraph.ValueOnY = true;
        XGraph.Antialias = _vm.ProfileAntialias;
        XGraph.LineColor = new SKColor(59, 130, 246); // Crisp Blue
        XGraph.SetMap((float)rect.X, (float)rect.Width);
        int xOffset = _vm.SelectedY * doc.Width;
        if ((uint)_vm.SelectedY < (uint)doc.Height && xOffset + doc.Width <= doc.Values.Length)
        {
            XGraph.SetSeries(doc.Values, xOffset, doc.Width, _vm.SelectedX, doc.DataMin, doc.DataMax, _vm.ProfileAutoscale, _vm.ConvertModeIndex);
        }

        YGraph.ValueOnY = false;
        YGraph.Antialias = _vm.ProfileAntialias;
        YGraph.LineColor = new SKColor(239, 68, 68); // Crisp Red
        YGraph.SetMap((float)rect.Y, (float)rect.Height);
        int yOffset = _vm.SelectedX * doc.Height;
        if ((uint)_vm.SelectedX < (uint)doc.Width && yOffset + doc.Height <= doc.TransposedValues.Length)
        {
            YGraph.SetSeries(doc.TransposedValues, yOffset, doc.Height, _vm.SelectedY, doc.DataMin, doc.DataMax, _vm.ProfileAutoscale, _vm.ConvertModeIndex);
        }

        _vm.UpdateScales(true, XGraph.ScaleMin, XGraph.ScaleMax);
        _vm.UpdateScales(false, YGraph.ScaleMin, YGraph.ScaleMax);
    }

    public void RefreshViewOptions()
    {
        Heatmap.NearestNeighbor = _vm.NearestNeighbor;
        Heatmap.KeepAspect = _vm.KeepAspect;
        RefreshProfiles();
    }

    void Wire()
    {
        Heatmap.CellSelected += (x, y) => _vm.SelectCell(x, y);
        Heatmap.Hovered += (x, y, value) => _vm.SetHover(x, y, value);
        Heatmap.ContentRectChanged += (_, _) => RefreshProfiles();
        XGraph.IndexChosen += index => _vm.SelectCell(index, _vm.SelectedY);
        YGraph.IndexChosen += index => _vm.SelectCell(_vm.SelectedX, index);
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.FilerCollapsed))
                ApplyFilerColumn();
        };

        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
        ApplyFilerColumn();
        RefreshViewOptions();
        TrySetIcon();
    }

    void ApplyFilerColumn()
    {
        bool collapsed = _vm.FilerCollapsed;
        BodyGrid.ColumnDefinitions[1].Width = collapsed ? new GridLength(0) : new GridLength(1);
        BodyGrid.ColumnDefinitions[2].MinWidth = collapsed ? 0 : 220;
        BodyGrid.ColumnDefinitions[2].Width = collapsed ? new GridLength(0) : new GridLength(290);
        FilerSplitter.IsVisible = !collapsed;
        FilerPanel.IsVisible = !collapsed;
    }

    void TrySetIcon()
    {
        try
        {
            using Stream stream = Avalonia.Platform.AssetLoader.Open(new Uri("avares://asterism/icone_asterism.ico"));
            Icon = new WindowIcon(stream);
        }
        catch (Exception)
        {
        }
    }

    void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            if (e.ClickCount == 2)
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            else
                BeginMoveDrag(e);
        }
    }

    void OnToggleFilerClick(object? sender, RoutedEventArgs e)
    {
        _vm.FilerCollapsed = !_vm.FilerCollapsed;
    }

    void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    void OnDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        IStorageItem[]? items = e.DataTransfer.TryGetFiles();
        if (items == null || items.Length == 0)
            return;

        var paths = new List<string>(items.Length);
        foreach (IStorageItem item in items)
        {
            string? path = item.TryGetLocalPath();
            if (!string.IsNullOrEmpty(path))
                paths.Add(path);
        }

        _ = _vm.DropPathsAsync(paths);
    }

    void OnFolderDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (FolderList.SelectedItem is FolderEntry entry)
            _vm.OpenFolder(entry);
    }

    void OnFolderKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && FolderList.SelectedItem is FolderEntry entry)
        {
            _vm.OpenFolder(entry);
            e.Handled = true;
        }
        else if (e.Key == Key.Back)
        {
            _ = _vm.GoParentAsync();
            e.Handled = true;
        }
    }

    void OnPatternKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        _ = _vm.ApplyPatternCommand.ExecuteAsync(null);
        e.Handled = true;
    }

    void OnExitClick(object? sender, RoutedEventArgs e) => Close();
}