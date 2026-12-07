using Asterism.Services;
using Asterism.ViewModels;
using Asterism.Views;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Asterism;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var config = ConfigService.Load();
            var vm = new MainWindowViewModel(config);
            var window = new MainWindow(vm);
            vm.Shell = window;
            desktop.MainWindow = window;
            desktop.ShutdownRequested += (_, _) => vm.SaveConfig();
            window.Opened += (_, _) => vm.Start(desktop.Args ?? []);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
