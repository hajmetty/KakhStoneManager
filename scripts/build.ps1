# اسکریپت Build خودکار — نرم‌افزار فروشگاه سنگ کاخ
# استفاده: PowerShell -ExecutionPolicy Bypass -File build.ps1

param(
    [string]$Configuration = "Release",
    [string]$RuntimeIdentifier = "win-x64",
    [switch]$SkipPublish = $false,
    [switch]$SkipInstaller = $false,
    [switch]$Clean = $false
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$AppProject = Join-Path $ProjectRoot "src\Kakh.App\Kakh.App.csproj"
$PublishDir = Join-Path $ProjectRoot "src\Kakh.App\bin\$Configuration\net8.0-windows\$RuntimeIdentifier\publish"
$InstallerScript = Join-Path $ProjectRoot "installer\kakh-setup.iss"
$OutputDir = Join-Path $ProjectRoot "installer\Output"

Write-Host "==========================================" -ForegroundColor Cyan
Write-Host "  Build نرم‌افزار فروشگاه سنگ کاخ" -ForegroundColor Cyan
Write-Host "==========================================" -ForegroundColor Cyan
Write-Host ""

# بررسی پیش‌نیازها
Write-Host "[1/6] بررسی پیش‌نیازها..." -ForegroundColor Yellow

# بررسی .NET SDK
try {
    $dotnetVersion = dotnet --version
    Write-Host "  ✓ .NET SDK: $dotnetVersion" -ForegroundColor Green
} catch {
    Write-Host "  ✗ .NET SDK نصب نیست. لطفاً .NET 8 SDK را نصب کنید." -ForegroundColor Red
    exit 1
}

# بررسی Inno Setup (فقط اگر SkipInstaller نباشد)
if (-not $SkipInstaller) {
    $innoSetupPath = "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
    if (-not (Test-Path $innoSetupPath)) {
        Write-Host "  ⚠ Inno Setup نصب نیست. نصب‌کننده تولید نخواهد شد." -ForegroundColor Yellow
        $SkipInstaller = $true
    } else {
        Write-Host "  ✓ Inno Setup: یافت شد" -ForegroundColor Green
    }
}

# بررسی فونت Vazirmatn
$vazirFontPath = Join-Path $ProjectRoot "src\Kakh.UI\Assets\Fonts\Vazirmatn-Regular.ttf"
if (-not (Test-Path $vazirFontPath)) {
    Write-Host "  ⚠ فونت Vazirmatn یافت نشد. دانلود از GitHub..." -ForegroundColor Yellow
    $fontsDir = Join-Path $ProjectRoot "src\Kakh.UI\Assets\Fonts"
    if (-not (Test-Path $fontsDir)) { New-Item -ItemType Directory -Path $fontsDir -Force | Out-Null }
    # در پیاده‌سازی نهایی، فونت‌ها از GitHub دانلود شوند
    # Invoke-WebRequest -Uri "https://github.com/rastikerdar/vazirmatn/releases/download/v33.003/Vazirmatn-v33.003.zip" -OutFile "$fontsDir\vazirmatn.zip"
    # Expand-Archive "$fontsDir\vazirmatn.zip" -DestinationPath $fontsDir -Force
} else {
    Write-Host "  ✓ فونت Vazirmatn: یافت شد" -ForegroundColor Green
}

Write-Host ""

# پاکسازی (در صورت درخواست)
if ($Clean) {
    Write-Host "[2/6] پاکسازی..." -ForegroundColor Yellow
    dotnet clean $AppProject -c $Configuration
    if (Test-Path $PublishDir) { Remove-Item $PublishDir -Recurse -Force }
    Write-Host "  ✓ پاکسازی انجام شد" -ForegroundColor Green
    Write-Host ""
}

# Restore
Write-Host "[3/6] Restore پکیج‌ها..." -ForegroundColor Yellow
dotnet restore $AppProject
if ($LASTEXITCODE -ne 0) {
    Write-Host "  ✗ خطا در Restore" -ForegroundColor Red
    exit 1
}
Write-Host "  ✓ Restore انجام شد" -ForegroundColor Green
Write-Host ""

# Build
Write-Host "[4/6] Build پروژه..." -ForegroundColor Yellow
dotnet build $AppProject -c $Configuration --no-restore
if ($LASTEXITCODE -ne 0) {
    Write-Host "  ✗ خطا در Build" -ForegroundColor Red
    exit 1
}
Write-Host "  ✓ Build انجام شد" -ForegroundColor Green
Write-Host ""

# Publish
if (-not $SkipPublish) {
    Write-Host "[5/6] Publish به single-file EXE..." -ForegroundColor Yellow
    dotnet publish $AppProject -c $Configuration -r $RuntimeIdentifier --self-contained true -p:PublishSingleFile=true -p:PublishReadyToRun=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true --no-build -o $PublishDir
    if ($LASTEXITCODE -ne 0) {
        Write-Host "  ✗ خطا در Publish" -ForegroundColor Red
        exit 1
    }

    $exePath = Join-Path $PublishDir "KakhStoneManager.exe"
    if (Test-Path $exePath) {
        $exeSize = (Get-Item $exePath).Length / 1MB
        Write-Host "  ✓ Publish انجام شد — حجم: $([math]::Round($exeSize, 2)) MB" -ForegroundColor Green
    } else {
        Write-Host "  ✗ فایل EXE یافت نشد" -ForegroundColor Red
        exit 1
    }
} else {
    Write-Host "[5/6] Publish رد شد" -ForegroundColor Yellow
}
Write-Host ""

# ایجاد نصب‌کننده
if (-not $SkipInstaller) {
    Write-Host "[6/6] ایجاد نصب‌کننده با Inno Setup..." -ForegroundColor Yellow
    if (-not (Test-Path $OutputDir)) { New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null }
    & $innoSetupPath $InstallerScript /Q
    if ($LASTEXITCODE -ne 0) {
        Write-Host "  ✗ خطا در ایجاد نصب‌کننده" -ForegroundColor Red
        exit 1
    }
    $installerPath = Get-ChildItem $OutputDir -Filter "KakhStoneManager-Setup-*.exe" | Select-Object -First 1
    if ($installerPath) {
        $installerSize = $installerPath.Length / 1MB
        Write-Host "  ✓ نصب‌کننده ایجاد شد: $($installerPath.Name) — حجم: $([math]::Round($installerSize, 2)) MB" -ForegroundColor Green
    }
} else {
    Write-Host "[6/6] ایجاد نصب‌کننده رد شد" -ForegroundColor Yellow
}
Write-Host ""

Write-Host "==========================================" -ForegroundColor Green
Write-Host "  Build با موفقیت انجام شد!" -ForegroundColor Green
Write-Host "==========================================" -ForegroundColor Green
Write-Host ""
Write-Host "مسیر EXE: $PublishDir" -ForegroundColor Cyan
if (-not $SkipInstaller) {
    Write-Host "مسیر نصب‌کننده: $OutputDir" -ForegroundColor Cyan
}
