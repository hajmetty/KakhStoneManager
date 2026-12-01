# اسکریپت تولید فایل .ico از لوگوی کاخ
# استفاده: PowerShell -ExecutionPolicy Bypass -File scripts\generate-ico.ps1
#
# این اسکریپت فایل kakh-logo.jpg را به kakh-logo.ico تبدیل می‌کند
# برای استفاده در نصب‌کننده Inno Setup و به‌عنوان ApplicationIcon

param(
    [string]$SourceImage = "..\src\Kakh.App\assets\kakh-logo.jpg",
    [string]$OutputIco = "..\src\Kakh.App\assets\kakh-logo.ico"
)

$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$SourceImage = Join-Path $ScriptDir $SourceImage
$OutputIco = Join-Path $ScriptDir $OutputIco

Write-Host "تولید فایل .ico از لوگوی کاخ..." -ForegroundColor Cyan
Write-Host "  منبع: $SourceImage" -ForegroundColor Gray
Write-Host "  خروجی: $OutputIco" -ForegroundColor Gray
Write-Host ""

if (-not (Test-Path $SourceImage)) {
    Write-Host "خطا: فایل منبع یافت نشد: $SourceImage" -ForegroundColor Red
    exit 1
}

# روش ۱: استفاده از ImageMagick (اگر نصب است)
$magick = Get-Command magick -ErrorAction SilentlyContinue
if ($magick) {
    Write-Host "استفاده از ImageMagick..." -ForegroundColor Yellow
    magick convert $SourceImage -define icon:auto-resize=256,128,96,64,48,32,16 $OutputIco
    if ($LASTEXITCODE -eq 0) {
        Write-Host "✓ فایل .ico ایجاد شد: $OutputIco" -ForegroundColor Green
        exit 0
    }
}

# روش ۲: استفاده از PowerShell با System.Drawing
Write-Host "استفاده از System.Drawing..." -ForegroundColor Yellow
try {
    Add-Type -AssemblyName System.Drawing

    # اندازه‌های مختلف برای فایل .ico چندگانه
    $sizes = @(256, 128, 64, 48, 32, 16)

    # بارگذاری تصویر منبع
    $sourceBitmap = [System.Drawing.Image]::FromFile($SourceImage)

    # ایجاد Bitmap با اندازه ۲۵۶ (حداکثر)
    $maxSize = 256
    $maxBitmap = New-Object System.Drawing.Bitmap $maxSize, $maxSize
    $graphics = [System.Drawing.Graphics]::FromImage($maxBitmap)
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality

    # محاسبه نسبت برای حفظ تناسب
    $sourceWidth = $sourceBitmap.Width
    $sourceHeight = $sourceBitmap.Height
    $ratio = [Math]::Min($maxSize / $sourceWidth, $maxSize / $sourceHeight)
    $newWidth = [int]($sourceWidth * $ratio)
    $newHeight = [int]($sourceHeight * $ratio)
    $x = [int](($maxSize - $newWidth) / 2)
    $y = [int](($maxSize - $newHeight) / 2)

    $graphics.DrawImage($sourceBitmap, $x, $y, $newWidth, $newHeight)
    $graphics.Dispose()

    # ذخیره به‌عنوان .ico
    # NOTE: System.Drawing.Bitmap مستقیماً از .ico پشتیبانی نمی‌کند
    # راه‌حل: استفاده از Icon.FromHandle
    $hicon = $maxBitmap.GetHicon()
    $icon = [System.Drawing.Icon]::FromHandle($hicon)

    # ذخیره
    $fs = [System.IO.File]::Create($OutputIco)
    $icon.Save($fs)
    $fs.Close()

    # پاکسازی
    $icon.Dispose()
    $maxBitmap.Dispose()
    $sourceBitmap.Dispose()

    Write-Host "✓ فایل .ico ایجاد شد: $OutputIco" -ForegroundColor Green

} catch {
    Write-Host "خطا در تولید .ico: $_" -ForegroundColor Red
    Write-Host ""
    Write-Host "راه‌حل جایگزین:" -ForegroundColor Yellow
    Write-Host "  ۱. فایل kakh-logo.jpg را با ابزار آنلاین (مثل https://icoconvert.com) به .ico تبدیل کنید."
    Write-Host "  ۲. فایل تولید‌شده را در مسیر src/Kakh.App/assets/kakh-logo.ico ذخیره کنید."
    exit 1
}

Write-Host ""
Write-Host "نکته:" -ForegroundColor Cyan
Write-Host "  برای فعال‌سازی ApplicationIcon در csproj، خط زیر را اضافه کنید:"
Write-Host "    <ApplicationIcon>assets\kakh-logo.ico</ApplicationIcon>"
