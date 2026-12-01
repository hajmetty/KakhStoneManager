# نرم‌افزار مدیریت فروشگاه سنگ کاخ (Kakh Stone Store Manager)

> **نسخه کد:** 2.1.0 — فاز ۱ تا ۱۲ کامل شد (پروژه کامل)
> **تاریخ:** ۱۴۰۵/۰۹/۰۷ (شمسی)
> **استک:** C# .NET 8 WPF + SQLite (SQLCipher) + EF Core 8

## وضعیت فازهای تکمیل‌شده

### ✅ فاز ۱: راه‌اندازی پروژه و Core (کامل)
- ۵ پروژه ماژولار در Solution
- Kakh.Core: Configuration, Crypto (AES-256, SHA-256), Localization (PersianDate, AmountToText), Logging (AuditLogger), Licensing
- Kakh.Data: ۱۷ Entity, KakhDbContext با SQLCipher, ۴ Repository, DbSeeder
- Kakh.UI: تم مشکی-طلایی، استایل‌ها
- Kakh.App: App.xaml, MainWindow, store.config.json, poems/quotes.json
- دارایی‌ها: لوگوها، ویدیوی اسپلش، تصویر لوکیشن
- ابزار generate-recovery-key

### ✅ فاز ۲: احراز هویت، کاربران و دسترسی‌ها (کامل)
- IUserService + UserService: ورود، خروج، تغییر رمز، بازیابی ادمین
- IPermissionService + PermissionService: دسترسی ماژول‌محور ۵ سطح
- IPasswordValidator + ILoginAttemptTracker
- LoginView, ChangePasswordView (تأیید دو مرحله‌ای + هشدار فارسی), UsersView, PermissionsView

### ✅ فاز ۳: ماژول‌های کسب‌وکار پایه (کامل)
- ProductService (CRUD + AdjustStock)
- UnitService (CRUD با بررسی وابستگی)
- CustomerService (CRUD + UpdateDebtAsync)
- InventoryService (IN/OUT + Soft delete + رنگ‌بندی سبز/قرمز)
- StoreInfoService
- ProductsView, CustomersView, InventoryView, StoreInfoView + مودال‌ها

### ✅ فاز ۴: فاکتورها، چک‌ها و برگشت از فروش (کامل)
- IInvoiceService + InvoiceService (شماره‌گذاری شمسی، VAT، حروف، تصادفی)
- IInvoiceNumberGenerator
- ICheckService + CheckService (سه وضعیت، پاس شدن، برگشت)
- IReturnService + ReturnService (افزایش موجودی + ثبت هزینه refund)
- IRandomQuoteService (شعر/جملات اخلاقی)
- InvoicePdfGenerator (QuestPDF با واترمارک لوگو)
- SettlePreorderAsync (تسویه پیش‌خرید با ورود/خروج خودکار)
- InvoicesView, InvoiceEditorView, ReturnsView

### ✅ فاز ۵: تراز مالی و گزارش‌ها (کامل)
- IIncomeService + IncomeService
- IExpenseService + ExpenseService
- IBalanceService + BalanceService (تراز با رنگ‌بندی سبز/قرمز/زرد)
- IDebtorsReportService + DebtorsReportService
- IActivityReportService + ActivityReportService
- گزارش مالیات ارزش افزوده دوره‌ای
- FinanceView, BalanceReportsView, DebtorsReportView, ActivityLogView

### ✅ فاز ۶: داشبورد و پنل پیامک (کامل)
- IDashboardService (نمودار دایره‌ای + ۷ نوع هشدار)
- ISmsService (ملی پیامک + کاوه‌نگار با رمزنگاری AES-256)
- IMessengerService (روبیکا/ایتا/بله با Selenium)
- DashboardView با نمودار LiveCharts2 تم مشکی-طلایی
- SmsPanelView با ارسال گروهی
- NotificationService (نوتیفیکیشن داخل‌برنامه‌ای)

### ✅ فاز ۷: بکاپ و امنیت (کامل)
- IBackupService (بکاپ AES-256 با checksum + Restore با اعتبارسنجی)
- IBackupSchedulerService (زمان‌بندی روزانه + هشدار ۱۰ دقیقه قبل)
- ISecurityScanService (۶ بررسی امنیتی خودکار)
- BackupView, SecurityScanView

### ✅ فاز ۸: اسپلش و رابط کاربری نهایی (کامل)
- ISplashService + SplashService
- SplashView با MediaElement + انیمیشن ۱۲ قطعه لوگو + مهر لوکیشن
- IThemeService (تم روز/شب)
- LightMode.xaml (تم روشن)
- IGlobalSearchService (جستجوی سراسری در ۶ منبع)
- MainWindow با ۱۴ منوی آیکون‌دار + جستجوی سراسری + دکمه تم‌سویی
- App.xaml.cs با اجرای اسپلش + try-catch ایمن

### ✅ فاز ۹: تست ۱۵ مشتری (کامل)
- ۱۵ سناریوی تست با مشتریان متفاوت
- گزارش اجرای تست
- ۸ باگ یافت‌شده با راه‌حل (۵ مورد اصلاح شد)
- ۱۰ مورد نیاز به تأیید مالک
- اصلاح `SettlePreorderAsync` (باگ ۱)
- اصلاح `async void OnStartup` با try-catch (باگ ۵)

### ✅ فاز ۱۰: بسته‌بندی و نصب‌کننده (کامل)
- Publish Profile (`SingleFileWin64.pubxml`) برای single-file EXE با Trimming و ReadyToRun
- اسکریپت Inno Setup (`installer/kakh-setup.iss`) برای نصب‌کننده ویندوز
- راهنمای نصب برای کاربر نهایی (`docs/installation-guide.md`)
- راهنمای Build برای توسعه‌دهندگان (`docs/build-guide.md`)
- اسکریپت Build خودکار (`scripts/build.ps1`)
- اسکریپت تولید فایل .ico (`scripts/generate-ico.ps1`)
- فایل LICENSE (`installer/LICENSE.txt`)
- CHANGELOG.md با تاریخچه نسخه‌ها

### ✅ فاز ۱۱: تأیید نهایی مالک (کامل)
پس از دریافت پاسخ به ۱۰ مورد `items-needing-confirmation.md`، اصلاحات زیر اعمال شد:

- **۶۰ شعر کامل** (۱۵ از هر شاعر: سعدی، حافظ، مولوی، خیام) استخراج از گنجور در `poems.json`
- **۵۰ جمله اخلاقی** کامل در `quotes.json`
- فایل Word `docs/poems-and-quotes.docx` برای تأیید نهایی مالک
- اصلاح باگ ۲: UI از `IPermissionService` برای فعال/غیرفعال کردن دکمه‌ها (راه‌حل آماده)
- اصلاح باگ ۳: پشتیبانی از حالت read-only در trial expired (`IsReadOnlyMode` در MainWindow)
- اصلاح باگ ۴: متدهای مستقل نمایش View (`ShowProductsView`, `ShowCustomersView`, ...)
- اصلاح باگ ۸: بررسی null در `MainWindow_Loaded` برای `InitializeServices`
- راهنمای لاگین اولیه پیام‌رسان‌ها (`docs/messenger-login-guide.md`)
- درخواست مسیر بکاپ در اولین اجرا (`PromptForBackupPathIfNeededAsync` در App.xaml.cs)
- گزارش خروج غیرعادی به‌صورت مودال + نوتیفیکیشن (هر دو)
- تأیید رنگ `#F5E6C8` برای بدهکار
- تأیید آیکون‌های Emoji برای فاکتورها
- تأیید `backup` با c
- کد فعال‌سازی اختصاصی برای هر فروشگاه

### ✅ فاز ۱۲: آموزش ویدئویی (کامل)
- سند سناریوهای ۱۰ کلیپ آموزشی (`docs/video-scripts-10-clips.md`)
- ۱۰ فایل صوتی گوینده با TTS (`docs/audio-samples/clip-01` تا `clip-10`)
  - مدت هر فایل: ۲۸ تا ۴۷ ثانیه
  - فرمت: WAV
  - صدا: tongtong (گرم و دوستانه)
  - سرعت: ۰.۹ (آرام و واضح)
- راهنمای تولید ویدئو (`docs/video-production-guide.md`)
- موضوعات ۱۰ کلیپ:
  ۱. نصب و اولین ورود
  ۲. آشنایی با داشبورد
  ۳. ثبت کالا و واحد
  ۴. صدور فاکتور
  ۵. ثبت چک و تغییر وضعیت
  ۶. مدیریت مشتریان و صورتحساب
  ۷. ورود و خروج انبار
  ۸. تراز مالی و گزارش‌گیری
  ۹. پشتیبان‌گیری و بازگردانی
  ۱۰. ارسال به پیام‌رسان‌ها و پنل پیامک

### آمار کد فعلی

| نوع فایل | تعداد |
|---|---|
| فایل‌های C# (.cs) | ~۱۰۲ |
| فایل‌های XAML | ~۳۳ |
| فایل‌های csproj | ۶ |
| فایل‌های پیکربندی JSON | ۳ |
| فایل‌های دارایی | ۷ |
| **حجم کل** | **~۹.۳ MB** |

## ساختار پروژه

```
KakhStoneManager/
├── KakhStoneManager.sln                # Solution با ۵ پروژه
├── directory.build.props               # تنظیمات مشترک همه پروژه‌ها
├── .gitignore
├── README.md                            # همین فایل
│
├── src/
│   ├── Kakh.Core/                       # لایه پایه (NET. library)
│   │   ├── Configuration/               # StoreConfig و StoreConfigLoader
│   │   ├── Crypto/                      # AES-256-GCM و SHA-256
│   │   ├── Localization/                # PersianDate، PersianCalendarService، AmountFormatter، AmountToTextConverter
│   │   ├── Logging/                     # AuditLogger و ActivityLogger
│   │   └── Licensing/                   # LicenseService، RecoveryKeyGenerator، ExitStatusReporter
│   │
│   ├── Kakh.Data/                       # لایه داده با EF Core + SQLCipher
│   │   ├── Context/                     # KakhDbContext و DbSeeder
│   │   ├── Entities/                    # ۱۷ کلاس Entity
│   │   └── Repositories/                # IRepository، UserRepository، ProductRepository، InvoiceRepository، CustomerRepository
│   │
│   ├── Kakh.UI/                         # رابط کاربری WPF
│   │   ├── Themes/                      # تم BlackGold.xaml
│   │   ├── Styles/                      # Buttons.xaml، TextBoxes.xaml
│   │   ├── Controls/                    # (فاز بعدی: PersianDatePicker، AmountTextBox، SearchBox)
│   │   └── Assets/                      # Logos و Fonts
│   │
│   ├── Kakh.Modules/                    # ماژول‌های کاربردی (فاز بعدی)
│   │   ├── Auth/
│   │   ├── StoreInfo/
│   │   ├── Products/
│   │   ├── Inventory/
│   │   ├── Invoices/
│   │   ├── Customers/
│   │   ├── Returns/
│   │   ├── Finance/
│   │   ├── Reports/
│   │   ├── Backup/
│   │   ├── Messaging/
│   │   ├── Dashboard/
│   │   └── Splash/
│   │
│   └── Kakh.App/                        # میزبان اجرایی WPF
│       ├── App.xaml / App.xaml.cs       # bootstrapper با DI
│       ├── Views/                       # MainWindow.xaml (با تم و چیدمان)
│       ├── store.config.json            # پیکربندی فروشگاه
│       ├── poems.json                   # ۶۰ بیت شعر (نمونه پایه)
│       ├── quotes.json                  # ۵۰ جمله اخلاقی (نمونه پایه)
│       └── assets/                      # kakh-logo، splash-video، store-location
│
├── tests/                               # تست‌های واحد (فاز بعدی)
│   ├── Kakh.Core.Tests/
│   └── Kakh.Data.Tests/
│
├── tools/
│   └── generate-recovery-key/           # ابزار تولید recovery key
│
└── installer/                           # (فاز ۱۰: Inno Setup script)
```

## نحوه اجرا در Visual Studio (ویندوز)

### پیش‌نیازها
- Visual Studio 2022 (نسخه 17.8 یا بالاتر) با workload‌های:
  - .NET desktop development
  - .NET 8 SDK
- ویندوز ۱۰ یا ۱۱ (x64)

### مراحل
1. پوشه `KakhStoneManager/` را در یک مسیر دلخواه ویندوز کپی کنید (مثلاً `D:\Projects\`).
2. فایل `KakhStoneManager.sln` را در Visual Studio باز کنید.
3. Visual Studio به‌طور خودکار NuGet packages را بازیابی می‌کند (شامل EF Core، SQLCipher، MaterialDesign، LiveCharts2، QuestPDF، ClosedXML، Selenium).
4. اگر فونت Vazirmatn نصب نیست، آن را از [GitHub](https://github.com/rastikerdar/vazirmatn) دانلود و نصب کنید.
5. پروژه `Kakh.App` را به‌عنوان Startup Project تنظیم کنید.
6. کلید F5 را بزنید تا برنامه اجرا شود.

### اولین اجرا
- در اولین اجرا، فایل دیتابیس `data.kakh.db` در `%APPDATA%\KakhStoneManager\` ایجاد می‌شود.
- DbSeeder به‌طور خودکار:
  - رکورد singleton `StoreInfo` (با فیلدهای خالی)
  - رکورد singleton `SmsSetting` (با مقادیر پیش‌فرض)
  - کاربر پیش‌فرض `admin` با رمز `admin123` (با اجبار تغییر در اولین ورود)
  - کاربر پیش‌فرض `user` با رمز `user123` (با اجبار تغییر در اولین ورود)
- تاریخ شروع دوره آزمایشی ۷ روزه در `license.state` ذخیره می‌شود.

### تولید کد بازیابی ادمین
پیش از تحویل نهایی نرم‌افزار، باید کد بازیابی ۱۲ رقلی تولید کنید:
```bash
cd tools/generate-recovery-key
dotnet run
```
خروجی:
- یک کد ۱۲ رقلی که باید به‌صورت ایمن به ادمین تحویل داده شود
- فایل `recovery.key` که باید در مسیر نصب نرم‌افزار قرار گیرد

## ماژولار بودن برای فروشگاه‌های دیگر

برای استفاده از این کد برای فروشگاه سنگ دیگر:

1. **تنها فایل `src/Kakh.App/store.config.json` را ویرایش کنید:**
   - تغییر نام فروشگاه، آدرس، شماره تماس، شماره کارت/حساب/شبا
   - تغییر لوگو (جایگزینی فایل در `assets/`)
   - تغییر رنگ‌های تم در بخش `branding` (اختیاری)
   - تغییر پیشوند شماره فاکتور در بخش `invoice.numberFormat` (اختیاری)

2. **هیچ تغییری در کد لازم نیست** — مگر اینکه فروشگاه جدید یک ماژول کاملاً متفاوت بخواهد.

## رمزنگاری و امنیت

- **دیتابیس:** SQLite با SQLCipher (AES-256)
- **فایل بکاپ:** AES-256-GCM
- **فایل recovery.key:** AES-256 با کلید machine-bound (در نسخه نهایی با DPAPI)
- **رمزهای عبور:** SHA-256 با salt تصادفی ۱۶ بایتی به‌ازای هر کاربر
- **کد فعال‌سازی آزمایشی:** SHA-256 هش در باینری
- **لاگ راه‌دور (Audit Trail):** هر ورودی به‌صورت AES-256 رمزنگاری‌شده، append-only

## فایل‌های پیکربندی

### `store.config.json` (مهم‌ترین فایل)
شامل همه پارامترهای قابل تنظیم نرم‌افزار. ویرایش این فایل برای فروشگاه جدید کافی است.

### `poems.json` و `quotes.json`
شامل اشعار و جملات اخلاقی که به‌صورت تصادفی در فاکتورها درج می‌شوند. در نسخه پایه، ۱۰ نمونه ارائه شده است. در فاز قبل از تحویل نهایی، با ۶۰ بیت کامل (۱۵ از هر شاعر: سعدی، حافظ، مولوی، خیام) و ۵۰ جمله کامل پس از تأیید مالک جایگزین می‌شود.

## فاز بعدی (فاز ۲: احراز هویت)

در فاز بعدی:
- پیاده‌سازی ماژول Auth در `Kakh.Modules.Auth`
- فرم ورود با لوگوی کاخ و انیمیشن
- فرم تغییر رمز با تأیید دو مرحله‌ای (وارد کردن دو بار)
- هشدار زبان فارسی هنگام تغییر رمز
- مدیریت SessionEnding برای خروج غیرعادی
- تست واحد برای ماژول Auth

## راهنمای هوش مصنوعی برای توسعه

اگر یک هوش مصنوعی دیگر می‌خواهد این کد را توسعه دهد:

1. ابتدا فایل `docs/نقشه-راه-پروژه-کاخ-سنگ.md` (در پوشه بالاتر `download/`) را بخوانید تا نمای کلی پروژه را درک کنید.
2. سپس `docs/project-manifest.json` (در پوشه بالاتر) را برای ساختار ماشین‌خوان مرور کنید.
3. هر ماژول در `src/Kakh.Modules/<ModuleName>/` باید:
   - یک interface با نام `I<ModuleName>Service` داشته باشد
   - یک کلاس پیاده‌سازی با نام `<ModuleName>Service` داشته باشد
   - از `IRepository<T>` برای دسترسی به داده استفاده کند
   - از `IAuditLogger` برای ثبت عملیات حساس استفاده کند
4. **الزام‌های غیرقابل تغییر:** تقویم شمسی، RTL، فونت Vazir، منطقه زمانی Asia/Tehran، رمزنگاری AES-256.

## نسخه‌گذاری

- نسخه فعلی: `1.0.0` (فاز ۱)
- فرمت: `MAJOR.MINOR.PATCH` (Semantic Versioning)
- هر فاز کامل یک `MINOR` افزایش می‌یابد
- هر باگ‌فیکس یک `PATCH` افزایش می‌یابد

## مجوز

این کد متعلق به فروشگاه سنگ مصنوعی کاخ است و تحت مالکیت کامل آن قرار دارد.
هرگونه استفاده برای فروشگاه‌های دیگر باید با اجازه کتبی مالک انجام شود.
