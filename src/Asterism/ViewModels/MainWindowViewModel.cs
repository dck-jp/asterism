using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Asterism.Models;
using Asterism.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SkiaSharp;

namespace Asterism.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    readonly AppConfig _config;
    HeatmapDocument? _doc;
    string? _path;
    int _loadGen;
    int _renderGen;
    int _selX;
    int _selY;
    bool _suppress = true;

    public MainWindowViewModel(AppConfig config)
    {
        _config = config;
        PatternText = string.IsNullOrWhiteSpace(config.CurrentPattern) ? "*.txt" : config.CurrentPattern;
        IsXyz = config.LoadAsXyz;
        ZColumn = Math.Max(3, config.ZColumn);
        ManualMin = config.MinimumValue ?? "";
        ManualMax = config.MaximumValue ?? "";
        UseManualMin = ManualMin.Length > 0;
        UseManualMax = ManualMax.Length > 0;
        NearestNeighbor = config.NearestNeighbor;
        KeepAspect = config.KeepAspect;
        ProfileAutoscale = config.ProfileAutoscale;
        ProfileAntialias = config.ProfileAntialias;
        ShowStrings = config.ShowStrings;
        RebuildPatterns();
        _suppress = false;
    }

    public IAppShell? Shell { get; set; }

    public ObservableCollection<FolderEntry> Folders { get; } = [];
    public ObservableCollection<FileEntry> Files { get; } = [];
    public ObservableCollection<string> Patterns { get; } = [];

    public int SelectedX => _selX;
    public int SelectedY => _selY;
    public double XScaleMinValue { get; private set; } = double.NaN;
    public double XScaleMaxValue { get; private set; } = double.NaN;
    public double YScaleMinValue { get; private set; } = double.NaN;
    public double YScaleMaxValue { get; private set; } = double.NaN;

    [ObservableProperty] private string _folderText = "";
    [ObservableProperty] private string _patternText = "*.txt";
    [ObservableProperty] private bool _isXyz;

    public bool IsGrid
    {
        get => !IsXyz;
        set
        {
            if (value)
                IsXyz = false;
        }
    }
    [ObservableProperty] private decimal _zColumn = 3;
    [ObservableProperty] private bool _filerCollapsed;
    [ObservableProperty] private FileEntry? _selectedFile;
    [ObservableProperty] private string _title = AppInfo.VerInfo;
    [ObservableProperty] private string _statusText = "ファイルを開いてください。";
    [ObservableProperty] private string _sizeText = "-";
    [ObservableProperty] private string _fileBytesText = "-";
    [ObservableProperty] private string _minText = "-";
    [ObservableProperty] private string _maxText = "-";
    [ObservableProperty] private string _pvText = "-";
    [ObservableProperty] private string _cursorText = "-";
    [ObservableProperty] private string _cursorCoordText = "-";
    [ObservableProperty] private string _cursorValueText = "-";
    [ObservableProperty] private string _selectedValueText = "-";
    [ObservableProperty] private string _headerText = "- Header Not Found -";
    [ObservableProperty] private string _topLeftCoordText = "(0, 0)";
    [ObservableProperty] private decimal _xValue;
    [ObservableProperty] private decimal _yValue;
    [ObservableProperty] private decimal _xMaximum;
    [ObservableProperty] private decimal _yMaximum;
    [ObservableProperty] private int _colorModeIndex = 1;
    [ObservableProperty] private int _convertModeIndex;
    [ObservableProperty] private bool _useManualMin;
    [ObservableProperty] private bool _useManualMax;
    [ObservableProperty] private string _manualMin = "";
    [ObservableProperty] private string _manualMax = "";
    [ObservableProperty] private bool _nearestNeighbor = true;
    [ObservableProperty] private bool _keepAspect;
    [ObservableProperty] private bool _profileAutoscale = true;
    [ObservableProperty] private bool _profileAntialias;
    [ObservableProperty] private bool _showStrings = true;
    [ObservableProperty] private bool _hasDocument;
    [ObservableProperty] private string _xScaleMin = "";
    [ObservableProperty] private string _xScaleMid = "";
    [ObservableProperty] private string _xScaleMax = "";
    [ObservableProperty] private string _yScaleMin = "";
    [ObservableProperty] private string _yScaleMid = "";
    [ObservableProperty] private string _yScaleMax = "";

    public void Start(string[] args)
    {
        foreach (string arg in args)
        {
            if (string.IsNullOrWhiteSpace(arg))
                continue;
            if (File.Exists(arg))
            {
                _ = OpenPathAsync(Path.GetFullPath(arg));
                return;
            }

            if (Directory.Exists(arg))
            {
                _ = SetFolderAsync(Path.GetFullPath(arg), null);
                return;
            }
        }

        string folder = _config.InitialDirectory;
        if (!Directory.Exists(folder))
            folder = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        if (!Directory.Exists(folder))
            folder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _ = SetFolderAsync(folder, null);
    }

    public void SaveConfig()
    {
        if (_config.ExitWithSavingDirectoryInfo && Directory.Exists(FolderText))
            _config.InitialDirectory = FolderText;
        _config.ShowStrings = ShowStrings;
        _config.MinimumValue = ManualMin ?? "";
        _config.MaximumValue = ManualMax ?? "";
        _config.CurrentPattern = string.IsNullOrWhiteSpace(PatternText) ? "*.txt" : PatternText.Trim();
        _config.LoadAsXyz = IsXyz;
        _config.ZColumn = (int)ZColumn;
        _config.NearestNeighbor = NearestNeighbor;
        _config.KeepAspect = KeepAspect;
        _config.ProfileAutoscale = ProfileAutoscale;
        _config.ProfileAntialias = ProfileAntialias;
        _config.FilePatterns.Clear();
        foreach (string pattern in Patterns)
            _config.FilePatterns.Add(pattern);
        _config.EnsureDefaults();
        ConfigService.Save(_config);
    }

    public void SelectCell(int x, int y)
    {
        if (_doc == null || _doc.Width <= 0 || _doc.Height <= 0)
            return;

        x = Math.Clamp(x, 0, _doc.Width - 1);
        y = Math.Clamp(y, 0, _doc.Height - 1);
        _selX = x;
        _selY = y;
        _suppress = true;
        XValue = x;
        YValue = y;
        _suppress = false;
        UpdateValueText();
        Shell?.ShowSelection(x, y);
        Shell?.RefreshProfiles();
    }

    public void SetHover(int x, int y, double value)
    {
        string text = FormatValue(value);
        CursorCoordText = $"( {x} , {y} )";
        CursorValueText = text;
        CursorText = $"({x}, {y})  {text}";
    }

    public void UpdateScales(bool xAxis, double min, double max)
    {
        if (double.IsNaN(min) || double.IsNaN(max))
        {
            if (xAxis)
            {
                XScaleMinValue = double.NaN;
                XScaleMaxValue = double.NaN;
                XScaleMin = "";
                XScaleMid = "";
                XScaleMax = "";
            }
            else
            {
                YScaleMinValue = double.NaN;
                YScaleMaxValue = double.NaN;
                YScaleMin = "";
                YScaleMid = "";
                YScaleMax = "";
            }

            return;
        }

        if (xAxis)
        {
            if (min == XScaleMinValue && max == XScaleMaxValue && XScaleMin.Length > 0)
                return;
            XScaleMinValue = min;
            XScaleMaxValue = max;
            XScaleMin = min.ToString("G5");
            XScaleMid = ((min + max) * 0.5).ToString("G5");
            XScaleMax = max.ToString("G5");
        }
        else
        {
            if (min == YScaleMinValue && max == YScaleMaxValue && YScaleMin.Length > 0)
                return;
            YScaleMinValue = min;
            YScaleMaxValue = max;
            YScaleMin = min.ToString("G5");
            YScaleMid = ((min + max) * 0.5).ToString("G5");
            YScaleMax = max.ToString("G5");
        }
    }

    public void OpenFolder(FolderEntry entry)
    {
        if (entry.Name == "..")
            _ = GoParentAsync();
        else
            _ = SetFolderAsync(entry.FullPath, null);
    }

    public async Task GoParentAsync()
    {
        if (string.IsNullOrWhiteSpace(FolderText))
            return;
        DirectoryInfo? parent = Directory.GetParent(FolderText);
        if (parent == null)
            return;
        await SetFolderAsync(parent.FullName, null);
    }

    public async Task DropPathsAsync(IReadOnlyList<string> paths)
    {
        string? directory = null;
        foreach (string path in paths)
        {
            if (File.Exists(path))
            {
                await OpenPathAsync(path);
                return;
            }

            if (directory == null && Directory.Exists(path))
                directory = path;
        }

        if (directory != null)
            await SetFolderAsync(directory, null);
    }

    public async Task OpenPathAsync(string path)
    {
        if (Directory.Exists(path))
        {
            await SetFolderAsync(path, null);
            return;
        }

        if (!File.Exists(path))
        {
            await AlertAsync($"ファイルが見つかりません。\n{path}");
            return;
        }

        string? folder = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(folder))
            return;
        await SetFolderAsync(folder, Path.GetFileName(path));
    }

    public async Task SetFolderAsync(string folder, string? selectName)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return;

        try
        {
            folder = Path.GetFullPath(folder);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            await AlertAsync(ex.Message);
            return;
        }

        if (!Directory.Exists(folder))
        {
            await AlertAsync($"フォルダが見つかりません。\n{folder}");
            return;
        }

        string pattern = string.IsNullOrWhiteSpace(PatternText) ? "*.txt" : PatternText.Trim();
        (FolderEntry[] dirs, FileEntry[] files) = await Task.Run(() => ListFolder(folder, pattern));

        _suppress = true;
        Folders.Clear();
        Files.Clear();
        foreach (FolderEntry dir in dirs)
            Folders.Add(dir);
        foreach (FileEntry file in files)
            Files.Add(file);
        FolderText = folder;

        FileEntry? match = null;
        if (!string.IsNullOrEmpty(selectName))
        {
            foreach (FileEntry file in Files)
            {
                if (string.Equals(file.Name, selectName, StringComparison.OrdinalIgnoreCase))
                {
                    match = file;
                    break;
                }
            }
        }

        SelectedFile = match ?? (Files.Count > 0 ? Files[0] : null);
        _suppress = false;

        if (SelectedFile != null)
            await LoadFileAsync(SelectedFile.FullPath);
        else
            StatusText = "該当するファイルがありません。";
    }

    [RelayCommand]
    private async Task OpenFileAsync()
    {
        if (Shell == null)
            return;
        string? path = await Shell.PickOpenFileAsync();
        if (path != null)
            await OpenPathAsync(path);
    }

    [RelayCommand]
    private async Task OpenFolderAsync()
    {
        if (Shell == null)
            return;
        string? path = await Shell.PickFolderAsync();
        if (path != null)
            await SetFolderAsync(path, null);
    }

    [RelayCommand]
    private async Task ReloadAsync()
    {
        if (_path != null)
            await LoadFileAsync(_path);
    }

    [RelayCommand]
    private async Task SavePngAsync()
    {
        if (Shell == null || _doc == null || _path == null)
            return;
        string suggested = Path.GetFileNameWithoutExtension(_path) + ".png";
        string? dest = await Shell.PickSaveAsync("PNG の保存", suggested, "png");
        if (dest == null)
            return;

        SKBitmap? bitmap = null;
        try
        {
            bitmap = await RenderCurrentAsync();
            if (bitmap == null)
                return;
            byte[] png = CsvHeatmapService.EncodePng(bitmap);
            await Task.Run(() => File.WriteAllBytes(dest, png));
            StatusText = "PNG を保存しました。";
        }
        catch (Exception ex)
        {
            await AlertAsync(ex.Message);
        }
        finally
        {
            bitmap?.Dispose();
        }
    }

    [RelayCommand]
    private async Task CopyImageAsync()
    {
        if (Shell == null || _doc == null)
            return;
        SKBitmap? bitmap = null;
        try
        {
            bitmap = await RenderCurrentAsync();
            if (bitmap == null)
                return;
            await Shell.SetClipboardImageAsync(bitmap);
            StatusText = "画像をコピーしました。";
        }
        catch (Exception ex)
        {
            await AlertAsync(ex.Message);
        }
        finally
        {
            bitmap?.Dispose();
        }
    }

    [RelayCommand]
    private async Task CopyXAsync() => await CopySeriesAsync(true);

    [RelayCommand]
    private async Task CopyYAsync() => await CopySeriesAsync(false);

    [RelayCommand]
    private Task RotateCwAsync() => ApplyTransformAsync(GridTransform.RotateCW);

    [RelayCommand]
    private Task RotateCcwAsync() => ApplyTransformAsync(GridTransform.RotateCCW);

    [RelayCommand]
    private Task Rotate180Async() => ApplyTransformAsync(GridTransform.Rotate180);

    [RelayCommand]
    private Task FlipHorizontalAsync() => ApplyTransformAsync(GridTransform.FlipHorizontal);

    [RelayCommand]
    private Task FlipVerticalAsync() => ApplyTransformAsync(GridTransform.FlipVertical);

    [RelayCommand]
    private async Task SaveGridAsync()
    {
        if (Shell == null || _doc == null || _path == null)
            return;
        string suggested = Path.GetFileNameWithoutExtension(_path) + ".txt";
        string? dest = await Shell.PickSaveAsync("グリッドの保存", suggested, "txt");
        if (dest == null)
            return;

        HeatmapDocument doc = _doc;
        try
        {
            await Task.Run(() => CsvHeatmapService.SaveGrid(doc, dest));
            StatusText = "グリッドを保存しました。";
        }
        catch (Exception ex)
        {
            await AlertAsync(ex.Message);
        }
    }

    [RelayCommand]
    private async Task BatchPngAsync()
    {
        if (Shell == null || string.IsNullOrWhiteSpace(FolderText))
            return;
        if (!TryManualRange(out double? min, out double? max, out string? error))
        {
            await AlertAsync(error ?? "範囲を解釈できません。");
            return;
        }

        string dir = Path.Combine(FolderText, "img");
        Directory.CreateDirectory(dir);
        FileEntry[] files = Files.ToArray();
        var color = CsvHeatmapService.ToColorMode(ColorModeIndex);
        var convert = CsvHeatmapService.ToConvertMode(ConvertModeIndex);
        bool oor = _config.EnablesOutOfRangeColor;
        var sk = new SKColor(_config.OutOfRangeR, _config.OutOfRangeG, _config.OutOfRangeB);
        bool xyz = IsXyz;
        int z = (int)ZColumn;
        long limit = (long)_config.AlarmFileSize * 1024 * 1024;
        int ok = 0;
        int ng = 0;

        foreach (FileEntry file in files)
        {
            HeatmapDocument? doc = null;
            SKBitmap? bitmap = null;
            try
            {
                var info = new FileInfo(file.FullPath);
                if (info.Length > limit)
                {
                    ng++;
                    continue;
                }

                doc = await CsvHeatmapService.LoadAsync(file.FullPath, xyz, z);
                HeatmapDocument captured = doc;
                bitmap = await Task.Run(() => CsvHeatmapService.Render(captured, min, max, color, convert, oor, sk));
                string dest = Path.Combine(dir, Path.GetFileNameWithoutExtension(file.Name) + ".png");
                byte[] png = CsvHeatmapService.EncodePng(bitmap);
                await Task.Run(() => File.WriteAllBytes(dest, png));
                ok++;
            }
            catch (Exception)
            {
                ng++;
            }
            finally
            {
                bitmap?.Dispose();
                doc?.Dispose();
            }
        }

        StatusText = $"一括保存 {ok} 件、失敗 {ng} 件（{dir}）。";
    }

    [RelayCommand]
    private async Task OpenSettingsAsync()
    {
        if (Shell == null)
            return;
        var editor = ConfigViewModel.From(_config);
        if (!await Shell.EditConfigAsync(editor))
            return;

        editor.Apply(_config);
        while (_config.FilePatterns.Count > _config.FileMaskNumber)
            _config.FilePatterns.RemoveAt(_config.FilePatterns.Count - 1);
        _config.EnsureDefaults();

        _suppress = true;
        ShowStrings = _config.ShowStrings;
        NearestNeighbor = _config.NearestNeighbor;
        KeepAspect = _config.KeepAspect;
        ProfileAutoscale = _config.ProfileAutoscale;
        ProfileAntialias = _config.ProfileAntialias;
        _suppress = false;
        RebuildPatterns();
        Shell.RefreshViewOptions();
        Shell.RefreshProfiles();
        ConfigService.Save(_config);
        if (_doc != null)
            await RenderAsync();
    }

    [RelayCommand]
    private void ShowAbout() => Shell?.ShowAbout();

    [RelayCommand]
    private void ShowRaw()
    {
        if (_doc != null)
            Shell?.ShowRaw(_doc);
    }

    [RelayCommand]
    private async Task ApplyPatternAsync()
    {
        string pattern = string.IsNullOrWhiteSpace(PatternText) ? "*.txt" : PatternText.Trim();
        _config.RememberPattern(pattern);
        RebuildPatterns();
        _suppress = true;
        PatternText = pattern;
        _suppress = false;
        if (!string.IsNullOrWhiteSpace(FolderText))
            await SetFolderAsync(FolderText, SelectedFile?.Name);
    }

    [RelayCommand]
    private Task RedrawAsync() => RenderAsync();

    [RelayCommand]
    private void OpenExplorer()
    {
        if (string.IsNullOrWhiteSpace(FolderText) || !Directory.Exists(FolderText))
            return;
        Process.Start(new ProcessStartInfo
        {
            FileName = FolderText,
            UseShellExecute = true,
        });
    }

    partial void OnSelectedFileChanged(FileEntry? value)
    {
        if (_suppress || value == null)
            return;
        _ = LoadFileAsync(value.FullPath);
    }

    partial void OnIsXyzChanged(bool value)
    {
        OnPropertyChanged(nameof(IsGrid));
        if (_suppress || SelectedFile == null)
            return;
        _ = LoadFileAsync(SelectedFile.FullPath);
    }

    partial void OnZColumnChanged(decimal value)
    {
        if (_suppress)
            return;
        if (value < 3)
        {
            _suppress = true;
            ZColumn = 3;
            _suppress = false;
            return;
        }

        if (IsXyz && SelectedFile != null)
            _ = LoadFileAsync(SelectedFile.FullPath);
    }

    partial void OnColorModeIndexChanged(int value)
    {
        if (!_suppress)
            _ = RenderAsync();
    }

    partial void OnConvertModeIndexChanged(int value)
    {
        if (!_suppress)
            _ = RenderAsync();
    }

    partial void OnUseManualMinChanged(bool value)
    {
        if (!_suppress)
            _ = RenderAsync();
    }

    partial void OnUseManualMaxChanged(bool value)
    {
        if (!_suppress)
            _ = RenderAsync();
    }

    partial void OnNearestNeighborChanged(bool value)
    {
        if (!_suppress)
            Shell?.RefreshViewOptions();
    }

    partial void OnKeepAspectChanged(bool value)
    {
        if (!_suppress)
            Shell?.RefreshViewOptions();
    }

    partial void OnProfileAutoscaleChanged(bool value)
    {
        if (!_suppress)
            Shell?.RefreshProfiles();
    }

    partial void OnProfileAntialiasChanged(bool value)
    {
        if (!_suppress)
            Shell?.RefreshProfiles();
    }

    partial void OnXValueChanged(decimal value)
    {
        if (_suppress || _doc == null)
            return;
        SelectCell((int)value, (int)YValue);
    }

    partial void OnYValueChanged(decimal value)
    {
        if (_suppress || _doc == null)
            return;
        SelectCell((int)XValue, (int)value);
    }

    async Task LoadFileAsync(string path)
    {
        int gen = ++_loadGen;
        try
        {
            var info = new FileInfo(path);
            long limit = (long)_config.AlarmFileSize * 1024 * 1024;
            if (info.Length > limit)
            {
                await AlertAsync($"ファイルサイズが{_config.AlarmFileSize}MBを超えています。\n読み込みをキャンセルします。\n設定から変更可能です。");
                return;
            }

            StatusText = "読み込み中...";
            HeatmapDocument doc = await CsvHeatmapService.LoadAsync(path, IsXyz, (int)ZColumn);
            if (gen != _loadGen)
            {
                doc.Dispose();
                return;
            }

            ReplaceDocument(doc, path, info.Length);
            await RenderAsync();
        }
        catch (Exception ex)
        {
            if (gen != _loadGen)
                return;
            StatusText = "読み込めませんでした。";
            await AlertAsync(ex.Message);
        }
    }

    void ReplaceDocument(HeatmapDocument doc, string path, long bytes)
    {
        HeatmapDocument? previous = _doc;
        Shell?.CloseRaw();
        _doc = doc;
        _path = path;
        _renderGen++;
        HasDocument = true;
        _suppress = true;
        XMaximum = Math.Max(0, doc.Width - 1);
        YMaximum = Math.Max(0, doc.Height - 1);
        XValue = 0;
        YValue = 0;
        _selX = 0;
        _selY = 0;
        _suppress = false;
        MinText = doc.DataMin.ToString("E6");
        MaxText = doc.DataMax.ToString("E6");
        PvText = (doc.DataMax - doc.DataMin).ToString("E6");
        SizeText = $"{doc.Width} x {doc.Height}";
        FileBytesText = bytes.ToString("N0") + " bytes";
        Title = $"{Path.GetFileName(path)} - {AppInfo.VerInfo}";
        StatusText = Path.GetFileName(path);
        HeaderText = string.IsNullOrWhiteSpace(doc.Header) ? "- Header Not Found -" : doc.Header;
        UpdateValueText();
        Shell?.ShowDocument(doc);
        Shell?.ShowSelection(0, 0);
        Shell?.RefreshProfiles();
        previous?.Dispose();
    }

    async Task RenderAsync()
    {
        if (Shell == null || _doc == null)
            return;
        if (!TryManualRange(out double? min, out double? max, out string? error))
        {
            await AlertAsync(error ?? "範囲を解釈できません。");
            return;
        }

        int gen = ++_renderGen;
        HeatmapDocument doc = _doc;
        var color = CsvHeatmapService.ToColorMode(ColorModeIndex);
        var convert = CsvHeatmapService.ToConvertMode(ConvertModeIndex);
        bool oor = _config.EnablesOutOfRangeColor;
        var sk = new SKColor(_config.OutOfRangeR, _config.OutOfRangeG, _config.OutOfRangeB);

        SKBitmap? bitmap = null;
        SKBitmap? bar = null;
        try
        {
            (bitmap, bar) = await Task.Run(() =>
            {
                if (doc.Width <= 0 || doc.Height <= 0)
                    return ((SKBitmap?)null, (SKBitmap?)null);
                SKBitmap image = CsvHeatmapService.Render(doc, min, max, color, convert, oor, sk);
                SKBitmap ramp = CsvHeatmapService.RenderColorBar(color);
                return ((SKBitmap?)image, (SKBitmap?)ramp);
            });

            if (gen != _renderGen || !ReferenceEquals(_doc, doc) || bitmap == null || bar == null)
                return;

            Shell.ShowBitmap(bitmap);
            Shell.ShowColorBar(bar);
            StatusText = _path == null ? StatusText : Path.GetFileName(_path);
        }
        catch (Exception ex)
        {
            if (gen != _renderGen || !ReferenceEquals(_doc, doc))
                return;
            StatusText = "描画に失敗しました。";
            await AlertAsync(ex.Message);
        }
        finally
        {
            bitmap?.Dispose();
            bar?.Dispose();
        }
    }

    async Task<SKBitmap?> RenderCurrentAsync()
    {
        if (_doc == null)
            return null;
        if (!TryManualRange(out double? min, out double? max, out string? error))
        {
            await AlertAsync(error ?? "範囲を解釈できません。");
            return null;
        }

        HeatmapDocument doc = _doc;
        var color = CsvHeatmapService.ToColorMode(ColorModeIndex);
        var convert = CsvHeatmapService.ToConvertMode(ConvertModeIndex);
        bool oor = _config.EnablesOutOfRangeColor;
        var sk = new SKColor(_config.OutOfRangeR, _config.OutOfRangeG, _config.OutOfRangeB);
        return await Task.Run(() => CsvHeatmapService.Render(doc, min, max, color, convert, oor, sk));
    }

    async Task ApplyTransformAsync(GridTransform kind)
    {
        if (_doc == null)
            return;
        int x = _selX;
        int y = _selY;
        _doc.Transform(kind, ref x, ref y);
        _suppress = true;
        XMaximum = Math.Max(0, _doc.Width - 1);
        YMaximum = Math.Max(0, _doc.Height - 1);
        _suppress = false;
        SizeText = $"{_doc.Width} x {_doc.Height}";
        SelectCell(x, y);
        Shell?.ShowDocument(_doc);
        await RenderAsync();
    }

    async Task CopySeriesAsync(bool row)
    {
        if (Shell == null || _doc == null)
            return;
        string text = row ? FormatRow(_doc, _selY) : FormatColumn(_doc, _selX);
        await Shell.SetClipboardTextAsync(text);
        StatusText = row ? "X断面をコピーしました。" : "Y断面をコピーしました。";
    }

    static string FormatRow(HeatmapDocument doc, int y)
    {
        ReadOnlySpan<double> span = doc.Row(y);
        var sb = new StringBuilder();
        for (int i = 0; i < span.Length; i++)
            sb.AppendLine(span[i].ToString(CultureInfo.CurrentCulture));
        return sb.ToString();
    }

    static string FormatColumn(HeatmapDocument doc, int x)
    {
        ReadOnlySpan<double> span = doc.Column(x);
        var sb = new StringBuilder();
        for (int i = 0; i < span.Length; i++)
            sb.AppendLine(span[i].ToString(CultureInfo.CurrentCulture));
        return sb.ToString();
    }

void UpdateValueText()
    {
        if (_doc == null)
        {
            SelectedValueText = "-";
            CursorCoordText = "-";
            CursorValueText = "-";
            CursorText = "-";
            return;
        }

        double value = _doc.ValueAt(_selX, _selY);
        string text = FormatValue(value);
        SelectedValueText = text;
        CursorCoordText = $"( {_selX} , {_selY} )";
        CursorValueText = text;
        CursorText = $"({_selX}, {_selY})  {text}";
    }

    void RebuildPatterns()
    {
        Patterns.Clear();
        foreach (string pattern in _config.FilePatterns)
            Patterns.Add(pattern);
    }

    bool TryManualRange(out double? min, out double? max, out string? error)
    {
        min = null;
        max = null;
        error = null;
        if (UseManualMin)
        {
            if (!TryParseNumber(ManualMin, out double value))
            {
                error = "最小値を数値として解釈できません。";
                return false;
            }

            min = value;
        }

        if (UseManualMax)
        {
            if (!TryParseNumber(ManualMax, out double value))
            {
                error = "最大値を数値として解釈できません。";
                return false;
            }

            max = value;
        }

        return true;
    }

    static bool TryParseNumber(string? text, out double value)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            value = 0;
            return false;
        }

        return double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value)
            || double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    static string FormatValue(double value) => double.IsFinite(value) ? value.ToString("E6") : "NaN";

    static (FolderEntry[] Folders, FileEntry[] Files) ListFolder(string folder, string pattern)
    {
        var dirs = new List<FolderEntry>();
        DirectoryInfo? parent = Directory.GetParent(folder);
        if (parent != null)
            dirs.Add(new FolderEntry("..", parent.FullName));

        try
        {
            foreach (string dir in Directory.EnumerateDirectories(folder))
            {
                string name = Path.GetFileName(dir);
                if (name.Length > 0)
                    dirs.Add(new FolderEntry(name, dir));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        var files = new List<FileEntry>();
        try
        {
            foreach (string file in Directory.EnumerateFiles(folder, pattern))
                files.Add(new FileEntry(Path.GetFileName(file), file));
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
        }

        if (dirs.Count > 1)
            dirs.Sort(1, dirs.Count - 1, Comparer<FolderEntry>.Create((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase)));
        files.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return (dirs.ToArray(), files.ToArray());
    }

    async Task AlertAsync(string message)
    {
        if (Shell != null)
            await Shell.AlertAsync(message);
    }
}
