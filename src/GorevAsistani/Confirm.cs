using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GorevAsistani;

/// <summary>Koyu temaya uyan küçük onay / bilgi penceresi (MessageBox yerine).</summary>
public static class Confirm
{
    public static bool Ask(Window? owner, string title, string message, string okText = "Tamam", bool danger = false)
        => Show(owner, title, message, okText, "Vazgeç", danger);

    public static void Info(Window? owner, string title, string message)
        => Show(owner, title, message, "Tamam", null, false);

    private static bool Show(Window? owner, string title, string message, string okText, string? cancelText, bool danger)
    {
        var result = false;

        var win = new Window
        {
            Title = title,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            SizeToContent = SizeToContent.Height,
            Width = 420,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            Owner = owner is { IsVisible: true } ? owner : null,
            FontFamily = (FontFamily)Application.Current.Resources["UiFontText"],
            Foreground = (Brush)Application.Current.Resources["Text"]
        };

        var card = new Border
        {
            Background = (Brush)Application.Current.Resources["BgElev"],
            BorderBrush = (Brush)Application.Current.Resources["Line"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(24, 22, 24, 20),
            Margin = new Thickness(16),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 28,
                ShadowDepth = 8,
                Opacity = 0.55,
                Color = Colors.Black
            }
        };

        var stack = new StackPanel();

        stack.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)Application.Current.Resources["Text"],
            TextWrapping = TextWrapping.Wrap
        });

        stack.Children.Add(new TextBlock
        {
            Text = message,
            FontSize = 13,
            Foreground = (Brush)Application.Current.Resources["TextDim"],
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 10, 0, 22)
        });

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        if (cancelText is not null)
        {
            var cancel = new Button
            {
                Content = cancelText,
                Style = (Style)Application.Current.Resources["Ghost"],
                Margin = new Thickness(0, 0, 8, 0),
                MinWidth = 96,
                IsCancel = true
            };
            cancel.Click += (_, _) => { result = false; win.Close(); };
            buttons.Children.Add(cancel);
        }

        var ok = new Button
        {
            Content = okText,
            Style = (Style)Application.Current.Resources[danger ? "Danger" : "Primary"],
            MinWidth = 96,
            IsDefault = true
        };
        ok.Click += (_, _) => { result = true; win.Close(); };
        buttons.Children.Add(ok);

        stack.Children.Add(buttons);
        card.Child = stack;
        win.Content = card;

        win.KeyDown += (_, e) => { if (e.Key == Key.Escape) { result = false; win.Close(); } };
        win.Loaded += (_, _) => ok.Focus();

        win.ShowDialog();
        return result;
    }
}
