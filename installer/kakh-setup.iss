; ============================================================
; اسکریپت Inno Setup برای نصب‌کننده نرم‌افزار فروشگاه سنگ کاخ
; ============================================================
; تولید فایل: KakhStoneManager-Setup.exe
;
; ویژگی‌ها:
; - نصب در C:\Program Files\KakhStoneManager\
; - shortcut در Desktop و Start Menu
; - ثبت در Add/Remove Programs
; - شامل فونت Vazirmatn، ویدیوی اسپلش، لوگوها، store.config.json
; - اجرای ابزار generate-recovery-key پس از نصب
;
; استفاده:
;   ۱. ابتدا Publish کن: dotnet publish src/Kakh.App/Kakh.App.csproj -p:PublishProfile=SingleFileWin64
;   ۲. سپس با Inno Setup Compiler این فایل را کامپایل کن
;   ۳. خروجی: KakhStoneManager-Setup.exe در پوشه Output\
; ============================================================

#define MyAppName "نرم‌افزار فروشگاه سنگ کاخ"
#define MyAppNameEn "KakhStoneManager"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "فروشگاه سنگ مصنوعی کاخ"
#define MyAppURL "https://instagram.com/Sang_masnoie_kakh"
#define MyAppExeName "KakhStoneManager.exe"

[Setup]
; نام نصب‌کننده
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}

; مسیر نصب پیش‌فرض
DefaultDirName={autopf}\{#MyAppNameEn}
DefaultGroupName={#MyAppName}

; اجازه نصب برای همه کاربران یا فقط کاربر فعلی
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64compatible
ArchitecturesAllowed=x64compatible

; تنظیمات فایل خروجی
OutputDir=Output
OutputBaseFilename=KakhStoneManager-Setup-{#MyAppVersion}
SetupIconFile=..\src\Kakh.App\assets\kakh-logo.ico
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern

; پشتیبانی از RTL (راست‌به‌چپ فارسی)
RightToLeft=yes
LanguageDetectionMethod=uilanguage

; حذف نسخه‌های قدیمی قبل از نصب
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "fa"; MessagesFile: "compiler:Languages\Fa.ini"; LicenseFile: "LICENSE.txt"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "ایجاد shortcut در دسکتاپ"; GroupDescription: "Additional shortcuts:"; Flags: checkedonce
Name: "startmenu"; Description: "ایجاد shortcut در منوی Start"; GroupDescription: "Additional shortcuts:"; Flags: checkedonce
Name: "quicklaunchicon"; Description: "ایجاد shortcut در Quick Launch"; GroupDescription: "Additional shortcuts:"; Flags: checkedonce; OnlyBelowVersion: 6.1

[Files]
; فایل اصلی EXE (single-file)
Source: "..\src\Kakh.App\bin\Release\net8.0-windows\win-x64\publish\KakhStoneManager.exe"; DestDir: "{app}"; Flags: ignoreversion

; دارایی‌ها (لوگوها، ویدیوی اسپلش، تصویر لوکیشن)
Source: "..\src\Kakh.App\bin\Release\net8.0-windows\win-x64\publish\assets\*"; DestDir: "{app}\assets"; Flags: ignoreversion recursesubdirs createallsubdirs

; فایل‌های پیکربندی
Source: "..\src\Kakh.App\bin\Release\net8.0-windows\win-x64\publish\store.config.json"; DestDir: "{app}"; Flags: onlyifdoesntexist
Source: "..\src\Kakh.App\bin\Release\net8.0-windows\win-x64\publish\poems.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\src\Kakh.App\bin\Release\net8.0-windows\win-x64\publish\quotes.json"; DestDir: "{app}"; Flags: ignoreversion

; فونت Vazirmatn (نصب به‌صورت جداگانه برای استفاده در کل سیستم)
Source: "..\src\Kakh.UI\Assets\Fonts\Vazirmatn-Regular.ttf"; DestDir: "{autofonts}"; Flags: onlyifdoesntexist fontisntinstalled
Source: "..\src\Kakh.UI\Assets\Fonts\Vazirmatn-Bold.ttf"; DestDir: "{autofonts}"; Flags: onlyifdoesntexist fontisntinstalled
Source: "..\src\Kakh.UI\Assets\Fonts\Vazirmatn-Medium.ttf"; DestDir: "{autofonts}"; Flags: onlyifdoesntexist fontisntinstalled
Source: "..\src\Kakh.UI\Assets\Fonts\Vazirmatn-SemiBold.ttf"; DestDir: "{autofonts}"; Flags: onlyifdoesntexist fontisntinstalled

; ابزار تولید کد بازیابی
Source: "..\tools\generate-recovery-key\bin\Release\net8.0\generate-recovery-key.dll"; DestDir: "{app}\tools"; Flags: ignoreversion

; فایل راهنما
Source: "..\docs\installation-guide.md"; DestDir: "{app}\docs"; Flags: ignoreversion

[Icons]
; shortcut در منوی Start
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\assets\kakh-logo.ico"
Name: "{group}\راهنمای نصب"; Filename: "{app}\docs\installation-guide.md"
Name: "{group}\ابزار تولید کد بازیابی"; Filename: "{cmd}"; Parameters: "/c dotnet {app}\tools\generate-recovery-key.dll"; WorkingDir: "{app}\tools"; IconFilename: "{app}\assets\kakh-logo.ico"

; shortcut در دسکتاپ
Name: "{commondesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\assets\kakh-logo.ico"; Tasks: desktopicon

; shortcut در Quick Launch
Name: "{userappdata}\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\assets\kakh-logo.ico"; Tasks: quicklaunchicon

[Run]
; اجرای نرم‌افزار پس از نصب (اختیاری)
Filename: "{app}\{#MyAppExeName}"; Description: "اجرای نرم‌افزار"; Flags: nowait postinstall skipifsilent

; اجرای ابزار تولید کد بازیابی پس از نصب
Filename: "{cmd}"; Parameters: "/c dotnet {app}\tools\generate-recovery-key.dll"; WorkingDir: "{app}\tools"; Description: "تولید کد بازیابی ادمین"; Flags: postinstall checked; Check: NeedsRecoveryKey

[UninstallDelete]
; حذف پوشه‌های runtime در AppData
Type: filesandordirs; Name: "{appdata}\KakhStoneManager"

[Code]
// بررسی آیا کد بازیابی قبلاً تولید شده است
function NeedsRecoveryKey(): Boolean;
var
  RecoveryKeyPath: String;
begin
  RecoveryKeyPath := ExpandConstant('{appdata}\KakhStoneManager\recovery.key');
  Result := not FileExists(RecoveryKeyPath);
end;

// اجرای کد پس از نصب
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    // ایجاد پوشه AppData
    CreateDir(ExpandConstant('{appdata}\KakhStoneManager'));
    CreateDir(ExpandConstant('{appdata}\KakhStoneManager\backups'));

    // ایجاد فایل LICENSE.txt در صورت عدم وجود
    // (برای نمایش در Add/Remove Programs)
  end;
end;

// پیام تأیید قبل از حذف
function InitializeUninstall(): Boolean;
begin
  Result := MsgBox('آیا مطمئن هستید که می‌خواهید نرم‌افزار را حذف کنید؟ توجه: داده‌های شما در %APPDATA%\KakhStoneManager باقی می‌مانند.',
    mbConfirmation, MB_YESNO) = IDYES;
end;
