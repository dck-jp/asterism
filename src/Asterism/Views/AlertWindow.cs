using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Asterism.Views;

public sealed class AlertWindow : Window
{
    public AlertWindow(string message)
    {
        Title = "asterism";
        Width = 480;
        SizeToContent = SizeToContent.Height;
        MinHeight = 140;
        MaxHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        CanResize = false;

        var button = new Button
        {
            Content = "OK",
            HorizontalAlignment = HorizontalAlignment.Right,
            MinWidth = 88,
            IsDefault = true,
        };
        button.Click += (_, _) => Close();

        Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 12,
            Children =
            {
                new TextBlock
                {
                    Text = message,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                },
                button,
            },
        };
    }
}
