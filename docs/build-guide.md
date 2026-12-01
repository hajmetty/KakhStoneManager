# راهنمای Build و Release

این سند برای توسعه‌دهندگان است که می‌خواهند نرم‌افزار را Build و Release کنند.

---

## پیش‌نیازهای محیط توسعه

### ۱. ابزارهای لازم
- **Visual Studio 2022** (نسخه 17.8+) با workload‌های:
  - .NET desktop development
  - .NET 8 SDK
- **Inno Setup 6** (برای ایجاد نصب‌کننده) — دانلود از [jrsoftware.org](https://jrsoftware.org/isdl.php)
- **PowerShell 5.1+** (همراه ویندوز)
- **Git** (برای کنترل نسخه)

### ۲. ویندوز
- Windows 10 یا 11 (x64) — به‌دلیل WPF، فقط ویندوز پشتیبانی می‌شود.

---

## Build پروژه

### روش ۱: با Visual Studio
۱. فایل `KakhStoneManager.sln` را در Visual Studio باز کنید.
۲. Configuration را روی **Release** تنظیم کنید.
۳. **Build > Build Solution** را انتخاب کنید (Ctrl+Shift+B).
۴. خروجی در `src/Kakh.App/bin/Release/net8.0-windows/` قرار می‌گیرد.

### روش ۲: با dotnet CLI
```bash
cd KakhStoneManager
dotnet build -c Release
```

### روش ۳: با اسکریپت PowerShell (توصیه می‌شود)
```powershell
cd KakhStoneManager
PowerShell -ExecutionPolicy Bypass -File scripts\build.ps1
```

این اسکریپت به‌طور خودکار:
۱. پیش‌نیازها را بررسی می‌کند.
۲. Restore و Build می‌کند.
۳. Publish به single-file EXE انجام می‌دهد.
۴. نصب‌کننده Inno Setup را تولید می‌کند.

---

## Publish به single-file EXE

### با dotnet CLI
```bash
cd KakhStoneManager
dotnet publish src/Kakh.App/Kakh.App.csproj -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:PublishReadyToRun=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true
```

خروجی در: `src/Kakh.App/bin/Release/net8.0-windows/win-x64/publish/KakhStoneManager.exe`

### ویژگی‌ها
- **Single File:** همه وابستگی‌ها در یک فایل EXE
- **Self-Contained:** نیازی به نصب .NET 8 روی سیستم کاربر نیست
- **ReadyToRun:** کامپایل AOT برای شروع سریع‌تر
- **Compression:** فشرده‌سازی برای کاهش حجم

---

## ایجاد نصب‌کننده

### پیش‌نیازها
۱. Publish به single-file EXE (طبق بالا).
۲. نصب **Inno Setup 6**.

### مراحل
۱. **Inno Setup Compiler** را اجرا کنید.
۲. فایل `installer/kakh-setup.iss` را باز کنید.
۳. **Build > Compile** را انتخاب کنید (Ctrl+F7).
۴. خروجی در `installer/Output/KakhStoneManager-Setup-1.0.0.exe` قرار می‌گیرد.

### با اسکریپت PowerShell
```powershell
PowerShell -ExecutionPolicy Bypass -File scripts\build.ps1
```

### با Command Line
```bash
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\kakh-setup.iss
```

---

## نسخه‌گذاری

نسخه‌گذاری به‌صورت Semantic Versioning: `MAJOR.MINOR.PATCH`

### فایل‌های لازم برای به‌روزرسانی:
۱. `directory.build.props` — `Version` را به‌روزرسانی کنید.
۲. `src/Kakh.App/Kakh.App.csproj` — `Version` را به‌روزرسانی کنید.
۳. `installer/kakh-setup.iss` — `MyAppVersion` را به‌روزرسانی کنید.
۴. `src/Kakh.App/store.config.json` — `version` را به‌روزرسانی کنید.

### نمونه:
```xml
<Version>1.1.0</Version>
```

---

## Build برای تست

### Build Debug
```bash
dotnet build -c Debug
```

### Build با لاگ تفصیلی
```bash
dotnet build -c Release -v detailed
```

### Build با گزارش خطا
```bash
dotnet build -c Release --no-incremental
```

---

## تست نصب‌کننده

### تست روی ویندوز تمیز
۱. یک **Virtual Machine** با ویندوز تمیز ایجاد کنید.
۲. نصب‌کننده `KakhStoneManager-Setup-1.0.0.exe` را اجرا کنید.
۳. مراحل نصب را به‌طور کامل تست کنید:
   - مسیر نصب
   - shortcut‌ها در Desktop و Start Menu
   - نصب فونت Vazirmatn
   - تولید کد بازیابی
   - اولین اجرا
۴. پس از نصب، نرم‌افزار را اجرا و تست کنید.
۵. نصب‌کننده را حذف کنید و مطمئن شوید همه چیز به‌درستی پاک می‌شود.

### تست‌های ضروری
- ✅ نصب بدون خطا
- ✅ ایجاد shortcut در Desktop
- ✅ ایجاد shortcut در Start Menu
- ✅ ثبت در Add/Remove Programs
- ✅ نصب فونت Vazirmatn
- ✅ تولید کد بازیابی
- ✅ اولین اجرا بدون خطا
- ✅ حذف بدون خطا
- ✅ حفظ داده‌ها در AppData پس از حذف

---

## ساختار فایل‌های Release

```
KakhStoneManager-Setup-1.0.0.exe          # نصب‌کننده (حدود ۸۰-۱۰۰ MB)
```

### محتوای نصب‌کننده:
- `KakhStoneManager.exe` (single-file، شامل همه وابستگی‌ها)
- `assets/` (لوگوها، ویدیوی اسپلش، تصویر لوکیشن)
- `store.config.json` (پیکربندی پایه)
- `poems.json` و `quotes.json` (اشعار و جملات)
- `tools/generate-recovery-key.dll` (ابزار تولید کد بازیابی)
- `docs/installation-guide.md` (راهنمای نصب)
- فونت‌های Vazirmatn (نصب در fonts ویندوز)

---

## نمونه Release Process

### مرحله ۱: آماده‌سازی
۱. همه تغییرات را commit کنید.
۲. شماره نسخه را در فایل‌های لازم به‌روزرسانی کنید.
۳. README و CHANGELOG را به‌روزرسانی کنید.

### مرحله ۲: Build
```powershell
PowerShell -ExecutionPolicy Bypass -File scripts\build.ps1 -Clean
```

### مرحله ۳: تست
۱. EXE را در `src/Kakh.App/bin/Release/net8.0-windows/win-x64/publish/` اجرا کنید.
۲. سناریوهای تست در `docs/test-scenarios-15-customers.md` را اجرا کنید.

### مرحله ۴: ایجاد نصب‌کننده
```bash
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\kakh-setup.iss
```

### مرحله ۵: تست نصب‌کننده
۱. روی Virtual Machine تمیز نصب کنید.
۲. همه تست‌های ضروری را اجرا کنید.

### مرحله ۶: Release
۱. فایل `KakhStoneManager-Setup-1.0.0.exe` را در GitHub Release یا محل توزیع آپلود کنید.
۲. کاربران را از Release جدید مطلع کنید.

---

## عیب‌یابی

### مشکل: Build با خطا مواجه می‌شود
- مطمئن شوید .NET 8 SDK نصب است: `dotnet --version`
- Restore را اجرا کنید: `dotnet restore`
- پاکسازی: `dotnet clean`

### مشکل: نصب‌کننده ایجاد نمی‌شود
- مطمئن شوید Inno Setup 6 نصب است.
- مسیر فایل `kakh-setup.iss` را بررسی کنید.
- فایل `kakh-logo.ico` در `src/Kakh.App/assets/` موجود است (در غیر این صورت، خط `SetupIconFile` را حذف کنید).

### مشکل: EXE خیلی بزرگ است
- `EnableCompressionInSingleFile=true` را در Publish Profile بررسی کنید.
- `PublishReadyToRun=true` حجم را افزایش می‌دهد اما سرعت شروع را بالا می‌برد. در صورت نیاز به حجم کمتر، آن را `false` کنید.

### مشکل: نصب‌کننده روی ویندوز قدیمی کار نمی‌کند
- Windows 10 نسخه ۱۸۰۹ یا بالاتر لازم است.
- معماری x64 لازم است.

---

## ابزارهای کمکی

### تولید کد بازیابی
```bash
cd tools/generate-recovery-key
dotnet run
```

### تولید کد فعال‌سازی لایسنس
```bash
cd tools/license-generator
dotnet run
```
(در پیاده‌سازی نهایی)

### ویرایش پیکربندی فروشگاه
```bash
cd tools/store-config-editor
dotnet run
```
(در پیاده‌سازی نهایی)
