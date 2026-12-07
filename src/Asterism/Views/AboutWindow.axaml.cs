using Asterism.ViewModels;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Asterism.Views;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        DataContext = new AboutViewModel();
    }

    void OnOk(object? sender, RoutedEventArgs e) => Close();
}
