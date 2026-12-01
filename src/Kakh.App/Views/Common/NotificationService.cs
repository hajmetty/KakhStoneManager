using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Kakh.App.Views.Common;

/// <summary>
/// سیستم نوتیفیکیشن داخل‌برنامه‌ای
/// نوتیفیکیشن‌های غیر تهاجمی در گوشه پایین-راست نمایش داده می‌شوند
/// و پس از چند ثانیه خودکار محو می‌شوند.
///
/// انواع:
/// - Info (طلایی)
/// - Success (سبز)
/// - Warning (زرد)
/// - Error (قرمز)
/// </summary>
public static class NotificationService
{
    private static Panel? _hostPanel;
    private static readonly Dispatcher _dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

    /// <summary>
    /// تنظیم پنل میزبان نوتیفیکیشن‌ها (معمولاً Grid اصلی MainWindow)
    /// </summary>
    public static void Initialize(Panel hostPanel)
    {
        _hostPanel = hostPanel;
    }

    public static void Info(string title, string message)
        => Show(title, message, NotificationType.Info);

    public static void Success(string title, string message)
        => Show(title, message, NotificationType.Success);

    public static void Warning(string title, string message)
        => Show(title, message, NotificationType.Warning);

    public static void Error(string title, string message)
        => Show(title, message, NotificationType.Error);

    /// <summary>
    /// نمایش نوتیفیکیشن
    /// </summary>
    private static void Show(string title, string message, NotificationType type)
    {
        if (_hostPanel == null)
        {
            // اگر میزبان تنظیم نشده، از MessageBox استفاده می‌کنیم
            MessageBox.Show($"{title}\n\n{message}", title,
                MessageBoxButton.OK,
                type == NotificationType.Error ? MessageBoxImage.Error :
                type == NotificationType.Warning ? MessageBoxImage.Warning :
                type == NotificationType.Success ? MessageBoxImage.Information :
                MessageBoxImage.Information);
            return;
        }

        _dispatcher.Invoke(() =>
        {
            var (bgColor, borderColor, textColor, icon) = GetColors(type);

            // ساخت کارت نوتیفیکیشن
            var border = new Border
            {
                Background = new SolidColorBrush(bgColor),
                BorderBrush = new SolidColorBrush(borderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(16),
                Margin = new Thickness(0, 0, 0, 8),
                Width = 360,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 10,
                    ShadowDepth = 2,
                    Opacity = 0.5
                }
            };

            var stack = new StackPanel();

            // عنوان با آیکون
            var titlePanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 6)
            };
            titlePanel.Children.Add(new TextBlock
            {
                Text = icon,
                FontSize = 18,
                Foreground = new SolidColorBrush(borderColor),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            titlePanel.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(textColor),
                VerticalAlignment = VerticalAlignment.Center
            });
            stack.Children.Add(titlePanel);

            // متن پیام
            stack.Children.Add(new TextBlock
            {
                Text = message,
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0xE6, 0xC8)),
                TextWrapping = TextWrapping.Wrap
            });

            border.Child = stack;

            // قرار دادن در گوشه پایین-راست
            Panel.SetZIndex(border, 1000);

            _hostPanel.Children.Add(border);

            // انیمیشن ورود
            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300));
            border.BeginAnimation(UIElement.OpacityProperty, fadeIn);

            // حذف خودکار پس از ۵ ثانیه
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(500));
                fadeOut.Completed += (sender, args) =>
                {
                    _hostPanel.Children.Remove(border);
                };
                border.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            };
            timer.Start();
        });
    }

    private static (Color bg, Color border, Color text, string icon) GetColors(NotificationType type)
    {
        return type switch
        {
            NotificationType.Info => (
                Color.FromRgb(0x1A, 0x1A, 0x1A),
                Color.FromRgb(0xD4, 0xAF, 0x37),
                Color.FromRgb(0xD4, 0xAF, 0x37),
                "ℹ"),

            NotificationType.Success => (
                Color.FromRgb(0x1B, 0x33, 0x00),
                Color.FromRgb(0x4C, 0xAF, 0x50),
                Color.FromRgb(0x4C, 0xAF, 0x50),
                "✓"),

            NotificationType.Warning => (
                Color.FromRgb(0x33, 0x26, 0x00),
                Color.FromRgb(0xFF, 0xC1, 0x07),
                Color.FromRgb(0xFF, 0xC1, 0x07),
                "⚠"),

            NotificationType.Error => (
                Color.FromRgb(0x33, 0x0D, 0x0D),
                Color.FromRgb(0xD3, 0x2F, 0x2F),
                Color.FromRgb(0xD3, 0x2F, 0x2F),
                "✗"),

            _ => (
                Color.FromRgb(0x1A, 0x1A, 0x1A),
                Color.FromRgb(0xD4, 0xAF, 0x37),
                Color.FromRgb(0xD4, 0xAF, 0x37),
                "ℹ")
        };
    }
}

public enum NotificationType
{
    Info,
    Success,
    Warning,
    Error
}
