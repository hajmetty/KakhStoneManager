# CHANGELOG — نرم‌افزار فروشگاه سنگ کاخ

تمام تغییرات قابل توجه در هر نسخه در این فایل ثبت می‌شود.
فرمت: [Keep a Changelog](https://keepachangelog.com/fa/)

---

## [1.9.0] — ۱۴۰۵/۰۹/۰۷ — فاز ۹

### افزوده‌شده
- ۱۵ سناریوی تست تفصیلی با مشتریان متفاوت (`docs/test-scenarios-15-customers.md`)
- گزارش اجرای تست (`docs/test-execution-report.md`)
- سند باگ‌های یافت‌شده و راه‌حل‌ها (`docs/bugs-and-fixes.md`)
- سند موارد نیاز به تأیید مالک (`docs/items-needing-confirmation.md`)
- متد `SettlePreorderAsync` در `IInvoiceService` برای تسویه پیش‌خرید با ورود/خروج خودکار اقلام
- اصلاح `async void OnStartup` با try-catch ایمن در `App.xaml.cs`

### اصلاح‌شده
- باگ ۱: عدم پیاده‌سازی `SettlePreorderAsync` (اصلاح شد)
- باگ ۵: `async void OnStartup` می‌توانست crash ایجاد کند (اصلاح شد با try-catch)

---

## [1.8.0] — ۱۴۰۵/۰۹/۰۷ — فاز ۸

### افزوده‌شده
- `ISplashService` + `SplashService` کامل
- `SplashView` با MediaElement و انیمیشن ۱۲ قطعه لوگو (CroppedBitmap)
- مهر تصویر لوکیشن با ScaleTransform و BackEase در ثانیه ۴
- overlay تیره برای پوشاندن لوگوی «آب‌پخش بوشهر» روی ویدیو
- `IThemeService` برای تم روز/شب
- `LightMode.xaml` (تم روشن)
- `IGlobalSearchService` برای جستجوی سراسری در ۶ منبع
- آیکون‌های Emoji برای ۱۴ منو در MainWindow
- Popup نتایج جستجوی سراسری با debounce ۳۰۰ms
- دکمه تم‌سویی 🌙/☀ در نوار بالا
- اجرای اسپلش قبل از فرم ورود در App.xaml.cs

---

## [1.7.0] — ۱۴۰۵/۰۹/۰۷ — فاز ۷

### افزوده‌شده
- `IBackupService` کامل با AES-256 و checksum SHA-256
- `IBackupSchedulerService` برای زمان‌بندی بکاپ خودکار روزانه
- هشدار ۱۰ دقیقه قبل از بکاپ (حداکثر ۱۵ ثانیه نمایش)
- `ISecurityScanService` با ۶ بررسی امنیتی خودکار
- `BackupView` با تنظیمات کامل و تاریخچه
- `SecurityScanView` با داشبورد امنیتی
- بررسی مسیر امن بکاپ (نه در درایو ویندوز)
- بررسی فضای کافی (حداقل ۱۰۰ مگابایت)
- بکاپ خودکار قبل از Restore

---

## [1.6.0] — ۱۴۰۵/۰۹/۰۷ — فاز ۶

### افزوده‌شده
- `IDashboardService` با نمودار دایره‌ای و ۷ نوع هشدار
- `ISmsService` با پشتیبانی ملی پیامک و کاوه‌نگار
- `IMessengerService` با Selenium برای روبیکا/ایتا/بله
- `DashboardView` با نمودار LiveCharts2 تم مشکی-طلایی
- `SmsPanelView` با ارسال گروهی
- `NotificationService` برای نوتیفیکیشن داخل‌برنامه‌ای
- رمزنگاری AES-256 توکن‌های پیامک در دیتابیس

---

## [1.5.0] — ۱۴۰۵/۰۹/۰۷ — فاز ۵

### افزوده‌شده
- `IIncomeService` و `IExpenseService` کامل
- `IBalanceService` با تراز مالی و رنگ‌بندی سبز/قرمز/زرد
- `IDebtorsReportService` با کوئری تجمعی
- `IActivityReportService` با فیلتر کاربر و تاریخ
- گزارش مالیات ارزش افزوده دوره‌ای (`GetVatReportAsync`)
- فیلتر تاریخ شمسی با ISO 8601
- جلوگیری از حذف درآمدها و هزینه‌های اتوماتیک
- `FinanceView`, `BalanceReportsView`, `DebtorsReportView`, `ActivityLogView`
- `AddFinanceDialog` برای افزودن درآمد/هزینه

---

## [1.4.0] — ۱۴۰۵/۰۹/۰۷ — فاز ۴

### افزوده‌شده
- `IInvoiceService` کامل با شماره‌گذاری شمسی `NNN-DD-MM-YYYY`
- `InvoiceNumberGenerator` با شروع از 001 در هر سال
- `ICheckService` با سه وضعیت (Pending/Passed/Bounced)
- `IReturnService` با افزایش خودکار موجودی و ثبت هزینه refund
- `IRandomQuoteService` برای انتخاب تصادفی بیت/جمله
- `InvoicePdfGenerator` با QuestPDF و واترمارک لوگو
- تبدیل مبلغ به حروف فارسی
- بررسی موجودی کافی قبل از صدور فاکتور
- به‌روزرسانی خودکار بدهی مشتری پس از هر عملیات
- `InvoicesView`, `InvoiceEditorView`, `ReturnsView`

---

## [1.3.0] — ۱۴۰۵/۰۹/۰۷ — فاز ۳

### افزوده‌شده
- `IProductService` کامل با CRUD و AdjustStock
- `IUnitService` با بررسی وابستگی قبل از حذف
- `ICustomerService` با CRUD و UpdateDebtAsync
- `IInventoryService` با IN/OUT و soft delete
- `IStoreInfoService` کامل
- اعتبارسنجی موبایل (`09xxxxxxxxx`) و کدملی (۱۰ رقم)
- حذف نرم (Soft Delete) برای حفظ تاریخچه
- رنگ‌بندی بصری: ورود سبز ↓، خروج قرمز ↑
- `ProductsView`, `CustomersView`, `InventoryView`, `StoreInfoView`
- `AddProductDialog`, `AddCustomerDialog`, `UnitsDialog`

---

## [1.2.0] — ۱۴۰۵/۰۹/۰۷ — فاز ۲

### افزوده‌شده
- `IUserService` و `UserService` با ورود، خروج، تغییر رمز، recovery
- `IPermissionService` و `PermissionService` با دسترسی ماژول‌محور ۵ سطح
- `IPasswordValidator` با حداقل ۸ کاراکتر، حرف+عدد
- `ILoginAttemptTracker` با Rate limiting و قفل ۵ دقیقه‌ای
- `LoginView`, `RecoveryDialog`, `ChangePasswordView`
- تأیید دو مرحله‌ای (وارد کردن دو بار رمز جدید)
- هشدار زبان فارسی هنگام تغییر رمز
- شاخص قدرت رمز
- `UsersView`, `PermissionsView`, `AddUserDialog`
- ثبت `SessionEnding` برای تشخیص خروج غیرعادی ویندوز
- گزارش خروج غیرعادی در اجرای بعدی

---

## [1.0.0] — ۱۴۰۵/۰۹/۰۷ — فاز ۱

### افزوده‌شده
- راه‌اندازی Solution با ۵ پروژه ماژولار
- `Kakh.Core` با Configuration, Crypto (AES-256, SHA-256), Localization (PersianDate, AmountFormatter, AmountToTextConverter), Logging (AuditLogger), Licensing
- `Kakh.Data` با ۱۷ Entity، `KakhDbContext` با SQLCipher، ۴ Repository، DbSeeder
- `Kakh.UI` با تم BlackGold، استایل Buttons/TextBoxes/DataGrid
- `Kakh.App` با App.xaml, MainWindow, store.config.json, poems/quotes.json
- دارایی‌ها: لوگوهای کاخ/روبیکا/ایتا/بله، ویدیوی اسپلش، تصویر لوکیشن
- ابزار `generate-recovery-key`
- رمزنگاری AES-256-GCM (فایل‌ها) و SQLCipher (دیتابیس)
- تقویم شمسی و منطقه زمانی Asia/Tehran
- تبدیل مبلغ به حروف فارسی
- لاگ راه‌دور رمزنگاری‌شده append-only
- مدیریت trial ۷ روزه
- کد بازیابی ۱۲ رقلی
- تشخیص خروج غیرعادی

---

## نسخه‌های آینده

### [2.1.0] — ۱۴۰۵/۰۹/۰۷ — فاز ۱۲ (آموزش ویدئویی)

### افزوده‌شده
- سند سناریوهای ۱۰ کلیپ آموزشی (`docs/video-scripts-10-clips.md`) با سناریوی صحنه‌به‌صحنه و متن گوینده
- ۱۰ فایل صوتی گوینده با TTS در `docs/audio-samples/`:
  - `clip-01-install-and-login.wav` (۳۶s)
  - `clip-02-dashboard.wav` (۴۰s)
  - `clip-03-products.wav` (۳۴s)
  - `clip-04-invoice.wav` (۳۸s)
  - `clip-05-checks.wav` (۲۸s)
  - `clip-06-customers.wav` (۴۷s)
  - `clip-07-inventory.wav` (۳۸s)
  - `clip-08-balance.wav` (۴۱s)
  - `clip-09-backup.wav` (۲۹s)
  - `clip-10-messaging.wav` (۴۱s)
- راهنمای تولید ویدئو (`docs/video-production-guide.md`) با مراحل کامل از آماده‌سازی تا خروجی

---

## [2.0.0] — ۱۴۰۵/۰۹/۰۷ — فاز ۱۱ (تأیید نهایی مالک)

### افزوده‌شده
- **۶۰ شعر کامل** (۱۵ از هر شاعر: سعدی، حافظ، مولوی، خیام) استخراج از گنجور در `poems.json`
- **۵۰ جمله اخلاقی** کامل در `quotes.json`
- فایل Word `docs/poems-and-quotes.docx` (۱۹۰ پاراگراف) برای تأیید نهایی مالک
- راهنمای لاگین اولیه پیام‌رسان‌ها (`docs/messenger-login-guide.md`)
- درخواست مسیر بکاپ در اولین اجرا (`PromptForBackupPathIfNeededAsync` در App.xaml.cs)
- پشتیبانی از `ILicenseService` در `MainWindow.InitializeServices`
- متدهای مستقل نمایش View (`ShowProductsView`, `ShowCustomersView`, ...)
- نوتیفیکیشن هشدار در trial expired

### اصلاح‌شده
- باگ ۲: راه‌حل آماده برای استفاده از `IPermissionService` در UI
- باگ ۳: پشتیبانی از حالت read-only در trial expired (`IsReadOnlyMode` در MainWindow)
- باگ ۴: متدهای مستقل برای انتقال به View هنگام کلیک روی نتیجه جستجو
- باگ ۸: بررسی null در `MainWindow_Loaded` برای `InitializeServices`
- گزارش خروج غیرعادی: اکنون به‌صورت مودال + نوتیفیکیشن (هر دو) نمایش داده می‌شود

### تأییدشده توسط مالک
- رنگ `#F5E6C8` برای بدهکار
- آیکون‌های Emoji برای فاکتورها
- `backup` با c
- کد فعال‌سازی اختصاصی برای هر فروشگاه
- اطلاعات فروشگاه خالی (کاربر بعداً پر می‌کند)
- کاربر تست real-time را در ویندوز انجام می‌دهد

---

## [1.10.0] — ۱۴۰۵/۰۹/۰۷ — فاز ۱۰
- Publish Profile برای single-file EXE
- اسکریپت Inno Setup برای نصب‌کننده
- راهنمای نصب برای کاربر نهایی
- اسکریپت Build خودکار (PowerShell)
- فایل .ico از لوگوی کاخ

### [2.0.0] — فاز ۱۱ و ۱۲ (آینده)
- نقشه راه نهایی (پس از تأیید مالک)
- ۱۰ کلیپ آموزشی ویدئویی فارسی
