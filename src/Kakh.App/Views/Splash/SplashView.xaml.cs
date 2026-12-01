using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Kakh.Modules.Splash;

namespace Kakh.App.Views.Splash;

/// <summary>
/// پنجره اسپلش
///
/// انیمیشن:
/// - ثانیه ۰-۴: پخش ویدیو + شروع حرکت قطعات لوگو به سمت مرکز
/// - ثانیه ۴: نمایش مهر تصویر لوکیشن با ScaleTransform
/// - ثانیه ۴-۸: تکمیل جمع‌شدن قطعات + نمایش نام نرم‌افزار
/// - ثانیه ۸-۱۰: مکث کوتاه برای مشاهده لوگوی کامل
/// - ثانیه ۱۰: بستن با fade out
/// </summary>
public partial class SplashView : Window
{
    private readonly SplashConfig _config;
    private readonly DispatcherTimer _stampTimer;
    private readonly DispatcherTimer _titleTimer;
    private List<Image> _logoPieces = new();

    public SplashView(SplashConfig config)
    {
        InitializeComponent();
        _config = config;

        // تایمر نمایش مهر در ثانیه ۴
        _stampTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(_config.StampAtSecond)
        };
        _stampTimer.Tick += (s, e) =>
        {
            _stampTimer.Stop();
            ShowLocationStamp();
        };

        // تایمر نمایش نام نرم‌افزار
        _titleTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(6)
        };
        _titleTimer.Tick += (s, e) =>
        {
            _titleTimer.Stop();
            ShowTitle();
        };

        Loaded += SplashView_Loaded;
    }

    private void SplashView_Loaded(object sender, RoutedEventArgs e)
    {
        LoadVideo();
        LoadLocationImage();
        CreateLogoPieces();
    }

    /// <summary>
    /// شروع انیمیشن کامل اسپلش
    /// </summary>
    public void StartAnimation()
    {
        // پخش ویدیو
        try
        {
            VideoPlayer.Position = TimeSpan.Zero;
            VideoPlayer.Play();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Video play error: {ex.Message}");
        }

        // فعال‌سازی overlay (اگر در پیکربندی فعال است)
        if (_config.OverlayExistingLogo)
        {
            LogoOverlay.Visibility = Visibility.Visible;
        }

        // شروع انیمیشن قطعات لوگو
        AnimateLogoPieces();

        // شروع تایمر مهر
        _stampTimer.Start();

        // شروع تایمر عنوان
        _titleTimer.Start();
    }

    private void LoadVideo()
    {
        var basePath = AppContext.BaseDirectory;
        var videoPath = Path.Combine(basePath, _config.VideoPath);

        if (File.Exists(videoPath))
        {
            VideoPlayer.Source = new Uri(videoPath);
        }
    }

    private void LoadLocationImage()
    {
        var basePath = AppContext.BaseDirectory;
        var imagePath = Path.Combine(basePath, _config.LocationImagePath);

        if (File.Exists(imagePath))
        {
            LocationImage.Source = new BitmapImage(new Uri(imagePath));
        }
    }

    /// <summary>
    /// ایجاد قطعات لوگوی کاخ
    /// در پیاده‌سازی نهایی، لوگوی Kاخ به N قطعه تقسیم می‌شود
    /// فعلاً با یک تصویر کامل و افکت‌های انیمیشن شبیه‌سازی می‌شود
    /// </summary>
    private void CreateLogoPieces()
    {
        var basePath = AppContext.BaseDirectory;
        var logoPath = Path.Combine(basePath, _config.LogoImagePath);

        if (!File.Exists(logoPath)) return;

        // NOTE: در پیاده‌سازی نهایی، لوگوی K به ۱۲ قطعه با CroppedBitmap تقسیم می‌شود:
        // var crop = new CroppedBitmap(bitmapSource, new Int32Rect(x, y, pieceWidth, pieceHeight));
        // هر قطعه به‌صورت جداگانه اضافه می‌شود

        // برای نمونه: ۴×۳ = ۱۲ قطعه از تصویر لوگو
        var rows = 3;
        var cols = 4;
        var pieceWidth = 100; // 400 / 4
        var pieceHeight = 133; // 400 / 3

        try
        {
            var fullBitmap = new BitmapImage(new Uri(logoPath));

            for (var row = 0; row < rows; row++)
            {
                for (var col = 0; col < cols; col++)
                {
                    var piece = new Image
                    {
                        Width = pieceWidth,
                        Height = pieceHeight,
                        Stretch = Stretch.UniformToFill,
                        Opacity = 0
                    };

                    // برش تصویر
                    var crop = new CroppedBitmap(fullBitmap,
                        new Int32Rect(
                            col * (fullBitmap.PixelWidth / cols),
                            row * (fullBitmap.PixelHeight / rows),
                            fullBitmap.PixelWidth / cols,
                            fullBitmap.PixelHeight / rows));
                    piece.Source = crop;

                    // موقعیت نهایی (مرکز Canvas)
                    var finalX = col * pieceWidth;
                    var finalY = row * pieceHeight;

                    // موقعیت اولیه پراکنده (تصادفی)
                    var random = new Random();
                    var startX = random.Next(-400, 800);
                    var startY = random.Next(-300, 700);
                    var startRotation = random.Next(-180, 180);

                    Canvas.SetLeft(piece, startX);
                    Canvas.SetTop(piece, startY);

                    var rotateTransform = new RotateTransform(startRotation, pieceWidth / 2.0, pieceHeight / 2.0);
                    piece.RenderTransform = rotateTransform;

                    LogoPiecesCanvas.Children.Add(piece);
                    _logoPieces.Add(piece);
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"CreateLogoPieces error: {ex.Message}");
        }
    }

    /// <summary>
    /// انیمیشن حرکت قطعات لوگو به سمت مرکز
    /// با easing function CubicEase برای حرکت نرم
    /// </summary>
    private void AnimateLogoPieces()
    {
        var rows = 3;
        var cols = 4;
        var pieceWidth = 100;
        var pieceHeight = 133;

        for (var i = 0; i < _logoPieces.Count; i++)
        {
            var piece = _logoPieces[i];
            var row = i / cols;
            var col = i % cols;

            var finalX = col * pieceWidth;
            var finalY = row * pieceHeight;

            // انیمیشن موقعیت X
            var xAnim = new DoubleAnimation
            {
                From = Canvas.GetLeft(piece),
                To = finalX,
                Duration = TimeSpan.FromMilliseconds(2000),
                BeginTime = TimeSpan.FromMilliseconds(200),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };

            // انیمیشن موقعیت Y
            var yAnim = new DoubleAnimation
            {
                From = Canvas.GetTop(piece),
                To = finalY,
                Duration = TimeSpan.FromMilliseconds(2000),
                BeginTime = TimeSpan.FromMilliseconds(200),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };

            // انیمیشن شفافیت (ظاهر شدن)
            var opacityAnim = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(800),
                BeginTime = TimeSpan.FromMilliseconds(200)
            };

            // انیمیشن چرخش به ۰
            var rotateTransform = piece.RenderTransform as RotateTransform;
            if (rotateTransform != null)
            {
                var rotateAnim = new DoubleAnimation
                {
                    From = rotateTransform.Angle,
                    To = 0,
                    Duration = TimeSpan.FromMilliseconds(2000),
                    BeginTime = TimeSpan.FromMilliseconds(200),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                rotateTransform.BeginAnimation(RotateTransform.AngleProperty, rotateAnim);
            }

            piece.BeginAnimation(Canvas.LeftProperty, xAnim);
            piece.BeginAnimation(Canvas.TopProperty, yAnim);
            piece.BeginAnimation(OpacityProperty, opacityAnim);
        }
    }

    /// <summary>
    /// نمایش مهر تصویر لوکیشن با ScaleTransform انیمیشن
    /// </summary>
    private void ShowLocationStamp()
    {
        LocationStamp.Visibility = Visibility.Visible;

        // انیمیشن Scale از 0 به 1
        var scaleXAnim = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(600),
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 }
        };

        var scaleYAnim = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(600),
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 }
        };

        StampScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnim);
        StampScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnim);
    }

    /// <summary>
    /// نمایش نام نرم‌افزار با fade in
    /// </summary>
    private void ShowTitle()
    {
        var titleAnim = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(800)
        };

        var versionAnim = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(800),
            BeginTime = TimeSpan.FromMilliseconds(400)
        };

        TitleText.BeginAnimation(OpacityProperty, titleAnim);
        VersionText.BeginAnimation(OpacityProperty, versionAnim);
    }

    private void VideoPlayer_MediaEnded(object sender, RoutedEventArgs e)
    {
        // تکرار ویدیو تا پایان زمان کل اسپلش
        VideoPlayer.Position = TimeSpan.Zero;
        VideoPlayer.Play();
    }
}
