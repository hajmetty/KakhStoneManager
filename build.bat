@echo off
cd /d "%~dp0"

echo ========================================
echo   KakhStoneManager - Build EXE
echo ========================================
echo.

echo Step 1: Check dotnet...
where dotnet >nul 2>nul
if errorlevel 1 (
    echo ERROR: dotnet not found!
    echo Please install .NET 8 SDK from:
    echo https://dotnet.microsoft.com/download/dotnet/8.0
    pause
    exit /b 1
)
echo OK - dotnet found.
echo.

echo Step 2: Restore packages...
dotnet restore KakhStoneManager.sln
if errorlevel 1 (
    echo ERROR: Restore failed!
    pause
    exit /b 1
)
echo OK - Restore done.
echo.

echo Step 3: Build...
dotnet build KakhStoneManager.sln -c Release
if errorlevel 1 (
    echo.
    echo ========================================
    echo ERROR: Build failed!
    echo Please send me the error messages above.
    echo ========================================
    pause
    exit /b 1
)
echo OK - Build successful.
echo.

echo Step 4: Publish EXE...
dotnet publish src\Kakh.App\Kakh.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
if errorlevel 1 (
    echo ERROR: Publish failed!
    pause
    exit /b 1
)
echo OK - Publish done.
echo.

echo ========================================
echo   SUCCESS! EXE file created at:
echo   %~dp0publish\KakhStoneManager.exe
echo ========================================
echo.

echo Copying EXE to main folder...
copy "publish\KakhStoneManager.exe" "KakhStoneManager.exe" >nul 2>nul

echo.
echo Login: admin / admin123
echo.
pause
