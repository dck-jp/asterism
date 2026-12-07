using Asterism.ViewModels;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace Asterism.Views;

public partial class ConfigWindow : Window
{
    public ConfigWindow()
        : this(new ConfigViewModel())
    {
    }

    public ConfigWindow(ConfigViewModel editor)
    {
        InitializeComponent();
        DataContext = editor;
        editor.PropertyChanged += (_, _) => UpdateSwatch();
        Opened += (_, _) => UpdateSwatch();
    }

    void OnOk(object? sender, RoutedEventArgs e) => Close(true);

    void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    async void OnBrowseFolder(object? sender, RoutedEventArgs e)
    {
        IReadOnlyList<IStorageFolder> folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "初期フォルダ",
            AllowMultiple = false,
        });
        if (folders.Count == 0 || DataContext is not ConfigViewModel vm)
            return;
        string? path = folders[0].TryGetLocalPath();
        if (path != null)
            vm.InitialDirectory = path;
    }

    void UpdateSwatch()
    {
        if (DataContext is not ConfigViewModel vm)
            return;
        byte r = (byte)Math.Clamp((int)Math.Round(vm.OutR), 0, 255);
        byte g = (byte)Math.Clamp((int)Math.Round(vm.OutG), 0, 255);
        byte b = (byte)Math.Clamp((int)Math.Round(vm.OutB), 0, 255);
        Swatch.Background = new SolidColorBrush(Color.FromRgb(r, g, b));
    }
}
