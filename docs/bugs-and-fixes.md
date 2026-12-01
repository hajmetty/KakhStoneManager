# باگ‌های یافت‌شده و اصلاحات — فاز ۹

> **نسخه:** 1.0.0 (فاز ۹)
> **تاریخ:** ۱۴۰۵/۰۹/۰۷

این سند باگ‌هایی را که در طول بررسی کد (code review) فاز ۹ یافت شده‌اند، فهرست می‌کند. هر باگ با اولویت، توضیح، و راه‌حل اصلاحی مشخص شده است.

---

## باگ ۱: عدم پیاده‌سازی متد `SettlePreorderAsync` (اولویت: بالا)

### توضیح
در سناریو ۳ (پیش‌خرید سفارشی)، پس از تسویه کامل پیش‌خرید، اقلام باید به‌صورت **اتوماتیک در موجودی فعلی اضافه و بلافاصله کسر** شوند. طبق مشخصات ماده ۳۱:

> «بعد از تسویه کامل پیش خرید سفارشی، اقلام و تعداد بصورت اتوماتیک در موجودی فعلی اضافه و بلافاصله کسر میشوند»

در کد فعلی `IInvoiceService`، متدی برای تسویه پیش‌خرید و انجام این عملیات وجود ندارد.

### راه‌حل پیشنهادی
اضافه کردن متد `SettlePreorderAsync` به `IInvoiceService`:

```csharp
Task<ServiceResult> SettlePreorderAsync(int userId, int invoiceId, long receivedAmount, string paymentDescription);
```

پیاده‌سازی:
```csharp
public async Task<ServiceResult> SettlePreorderAsync(int userId, int invoiceId, long receivedAmount, string paymentDescription)
{
    var invoice = await _invoiceRepository.GetByIdWithDetailsAsync(invoiceId);
    if (invoice == null)
        return ServiceResult.Fail("فاکتور یافت نشد.", "NOT_FOUND");

    if (invoice.Status != InvoiceStatus.Preorder)
        return ServiceResult.Fail("این فاکتور پیش‌خرید نیست.", "NOT_PREORDER");

    // ثبت دریافتی
    invoice.ReceivedAmount += receivedAmount;
    invoice.RemainingAmount = Math.Max(0, invoice.TotalAmount - invoice.ReceivedAmount);
    invoice.PaymentDescription = paymentDescription;

    if (invoice.RemainingAmount == 0)
    {
        invoice.Status = InvoiceStatus.Settled;

        // ورود و خروج خودکار اقلام
        foreach (var item in invoice.Items)
        {
            if (item.ProductId.HasValue)
            {
                // ورود به انبار
                await _inventoryService.RecordInAsync(
                    userId, item.ProductId.Value, item.Quantity,
                    InventoryReason.Preorder,
                    $"ورود از پیش‌خرید فاکتور {invoice.InvoiceNumber}",
                    invoice.Id, "invoice");

                // خروج فوری (چون قبلاً فروخته شده)
                await _inventoryService.RecordOutAsync(
                    userId, item.ProductId.Value, item.Quantity,
                    InventoryReason.Preorder,
                    $"خروج پیش‌خرید فاکتور {invoice.InvoiceNumber}",
                    invoice.Id, "invoice");
            }
        }
    }

    _invoiceRepository.Update(invoice);
    await _invoiceRepository.SaveChangesAsync();

    // ثبت درآمد
    _dbContext.Incomes.Add(new Income
    {
        Title = $"تسویه پیش‌خرید فاکتور {invoice.InvoiceNumber}",
        Amount = receivedAmount,
        Category = "preorder",
        ReferenceInvoiceId = invoiceId,
        CreatedBy = userId,
        CreatedAt = _calendar.FormatDateTime(DateTime.Now)
    });
    await _dbContext.SaveChangesAsync();

    _auditLogger.Log(userId, AuditAction.EditInvoice,
        $"تسویه پیش‌خرید فاکتور {invoice.InvoiceNumber}. مبلغ: {receivedAmount} ریال.");

    return ServiceResult.Ok();
}
```

---

## باگ ۲: UI از `IPermissionService` برای فعال/غیرفعال کردن دکمه‌ها استفاده نمی‌کند (اولویت: متوسط)

### توضیح
در سناریو ۱۴ (دسترسی User محدود)، `PermissionService.HasPermissionAsync` در سرویس پیاده‌سازی شده، اما View‌ها (مثل `InvoicesView`) هنوز از آن برای فعال/غیرفعال کردن دکمه‌های Add/Edit/Delete استفاده نمی‌کنند. در نتیجه، کاربر User با دسترسی محدود، می‌تواند دکمه‌ها را ببیند و کلیک کند (هرچند سرویس خطا می‌دهد).

### راه‌حل پیشنهادی
در هر View، در رویداد `Loaded`، دسترسی کاربر فعلی را بررسی کنید:

```csharp
private async void InvoicesView_Loaded(object sender, RoutedEventArgs e)
{
    // بررسی دسترسی
    if (_permissionService != null && _currentUser != null)
    {
        var canAdd = await _permissionService.HasPermissionAsync(
            _currentUser.Id, ModuleKeys.Invoices, PermissionAction.Add);
        var canEdit = await _permissionService.HasPermissionAsync(
            _currentUser.Id, ModuleKeys.Invoices, PermissionAction.Edit);
        var canDelete = await _permissionService.HasPermissionAsync(
            _currentUser.Id, ModuleKeys.Invoices, PermissionAction.Delete);

        NewInvoiceButton.IsEnabled = canAdd;
        EditButton.IsEnabled = canEdit;
        VoidButton.IsEnabled = canDelete;
    }

    await LoadInvoicesAsync();
}
```

این الگو باید در همه View‌ها (ProductsView, CustomersView, ...) اعمال شود.

---

## باگ ۳: UI در حالت trial expired دکمه‌های CRUD را غیرفعال نمی‌کند (اولویت: بالا)

### توضیح
طبق مشخصات ماده ۱:

> «به محض اتمام ۷ روز صرفاً قابلیت ورود به نرم افزار وجود داشته باشد و فقط بتوان منوها و اطلاعات را مشاهده کرد و اجازه هیچگونه تغییر و ویرایش و حذف حتی برای ادمین وجود نداشته باشد.»

در کد فعلی:
- `LicenseService.IsReadOnly` به‌درستی محاسبه می‌شود ✓
- اما در `MainWindow.xaml.cs` و View‌ها، این حالت برای غیرفعال کردن دکمه‌های CRUD استفاده نمی‌شود ✗

### راه‌حل پیشنهادی
۱. در `MainWindow.xaml.cs`، در ابتدای هر متد کلیک منو، بررسی کنید:

```csharp
private void InvoicesMenu_Click(object sender, RoutedEventArgs e)
{
    _invoicesView ??= new InvoicesView();

    // بررسی حالت read-only
    if (_licenseService?.IsReadOnly == true)
    {
        _invoicesView.SetReadOnlyMode(true);
    }

    MainContent.Content = _invoicesView;
    StatusText.Text = "منوی فعلی: فاکتورها";
}
```

۲. در هر View، متد `SetReadOnlyMode` اضافه کنید:

```csharp
public void SetReadOnlyMode(bool isReadOnly)
{
    NewInvoiceButton.IsEnabled = !isReadOnly;
    EditButton.IsEnabled = !isReadOnly;
    VoidButton.IsEnabled = !isReadOnly;
    // ...
}
```

۳. در `MainWindow`، در ابتدای `Loaded`، اگر `IsReadOnly=true`، یک پیام هشدار نمایش دهید:

```csharp
if (_licenseService?.IsReadOnly == true)
{
    NotificationService.Warning(
        "دوره آزمایشی به پایان رسیده",
        "فقط مشاهده امکان‌پذیر است. برای فعال‌سازی، با پشتیبانی تماس بگیرید.");
}
```

---

## باگ ۴: انتقال به View هنگام کلیک روی نتیجه جستجو با `RoutedEventArgs` اشتباه (اولویت: پایین)

### توضیح
در `MainWindow.xaml.cs`، متد `SearchResult_Click`:

```csharp
ProductsMenu_Click(this, EventArgs.Empty as RoutedEventArgs);
```

این کار با `null` به‌عنوان `RoutedEventArgs` فراخوانی می‌کند که می‌تواند در صورت بررسی null در متد، خطا ایجاد کند.

### راه‌حل پیشنهادی
متدهای کلیک منو را به متدهای مستقل برای نمایش View تغییر دهید:

```csharp
private void ShowProductsView()
{
    _productsView ??= new ProductsView();
    MainContent.Content = _productsView;
    StatusText.Text = "منوی فعلی: کالاها و واحدها";
}

private void ProductsMenu_Click(object sender, RoutedEventArgs e)
    => ShowProductsView();

// در SearchResult_Click:
case SearchEntityType.Product:
    ShowProductsView();
    break;
```

---

## باگ ۵: `async void OnStartup` در `App.xaml.cs` (اولویت: متوسط)

### توضیح
در `App.xaml.cs`، متد `OnStartup` به‌صورت `async void` تعریف شده است:

```csharp
protected override async void OnStartup(StartupEventArgs e)
```

این متد **استثنائات غیرقابل catch** می‌تواند ایجاد کند. اگر در زمان اجرای اسپلش یا راه‌اندازی دیتابیس خطا رخ دهد، برنامه به‌جای نمایش پیام خطا، crash می‌کند.

### راه‌حل پیشنهادی
همه عملیات async را در یک `try-catch` قرار دهید:

```csharp
protected override async void OnStartup(StartupEventArgs e)
{
    base.OnStartup(e);

    try
    {
        await InitializeApplicationAsync();
    }
    catch (Exception ex)
    {
        MessageBox.Show(
            $"خطا در راه‌اندازی نرم‌افزار:\n\n{ex.Message}\n\n{ex.StackTrace}",
            "خطای راه‌اندازی",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

        Shutdown(1);
    }
}

private async Task InitializeApplicationAsync()
{
    // همه کد موجود در OnStartup را اینجا منتقل کنید
    // ...
}
```

---

## باگ ۶: در `InvoiceService.CreateAsync`، اگر پیش‌خرید است، موجودی کالا بررسی نمی‌شود (اولویت: پایین)

### توضیح
در `InvoiceService.CreateAsync`، اگر `request.IsPreorder=true` باشد، بررسی موجودی کالا رد می‌شود. این درست است، اما اگر کاربر به‌اشتباه پیش‌خرید را با کالای موجود در انبار انتخاب کند، نیازی به پیش‌خرید نیست.

### راه‌حل پیشنهادی
هیچ اصلاحی لازم نیست — این رفتار طبق مشخصات است. فقط می‌توان یک هشدار در UI نمایش داد:

```csharp
// در InvoiceEditorView
if (IsPreorderCheckBox.IsChecked == true)
{
    // بررسی آیا کالای انتخاب‌شده موجود است
    // اگر بله، هشدار نمایش دهید
}
```

---

## باگ ۷: در `DbSeeder`، اگر کاربر ادمین از قبل موجود باشد، MustChangePwd به‌روزرسانی نمی‌شود (اولویت: پایین)

### توضیح
در `DbSeeder.SeedAsync`:

```csharp
if (!await context.Users.AnyAsync(e => e.Role == UserRole.Admin))
{
    // ایجاد کاربر ادمین جدید
}
```

اگر کاربر ادمین از قبل موجود باشد (مثلاً از نسخه قبلی)، `MustChangePwd` به‌روزرسانی نمی‌شود.

### راه‌حل پیشنهادی
این رفتار درست است — `DbSeeder` فقط در اولین اجرا کار می‌کند. اگر کاربر از قبل وجود داشته باشد، نباید تغییر کند. هیچ اصلاحی لازم نیست.

---

## باگ ۸: در `MainWindow.xaml.cs`، `InitializeServices` باید قبل از `Loaded` فراخوانی شود (اولویت: متوسط)

### توضیح
در `App.xaml.cs`:

```csharp
var mainWindow = new Views.MainWindow();

using (var scope = _services.CreateScope())
{
    var themeService = scope.ServiceProvider.GetRequiredService<IThemeService>();
    var searchService = scope.ServiceProvider.GetRequiredService<IGlobalSearchService>();
    mainWindow.InitializeServices(themeService, searchService);
}

mainWindow.Show();
```

ولی در `MainWindow.xaml.cs`، `Loaded` رویداد `ShowDashboard` را فراخوانی می‌کند. اگر `InitializeServices` بعد از `Loaded` فراخوانی شود، `_themeService` و `_searchService` null خواهند بود.

در حال حاضر، چون `InitializeServices` قبل از `Show` فراخوانی می‌شود، این مشکل وجود ندارد. اما اگر ترتیب تغییر کند، مشکل ایجاد می‌شود.

### راه‌حل پیشنهادی
برای ایمنی، در `MainWindow_Loaded`، بررسی null انجام دهید:

```csharp
private void MainWindow_Loaded(object sender, RoutedEventArgs e)
{
    if (Content is Panel rootPanel)
    {
        NotificationService.Initialize(rootPanel);
    }

    // اگر سرویس‌ها تزریق نشده‌اند، حالت نمونه اولیه
    if (_themeService == null)
    {
        // حالت نمونه اولیه — بدون تم پویا
    }

    ShowDashboard();
}
```

---

## خلاصه اصلاحات

| # | باگ | اولویت | وضعیت | فایل |
|---|---|---|---|---|
| ۱ | `SettlePreorderAsync` | بالا | راه‌حل آماده | `IInvoiceService.cs` |
| ۲ | UI از `IPermissionService` | متوسط | راه‌حل آماده | همه View‌ها |
| ۳ | UI در حالت trial expired | بالا | راه‌حل آماده | `MainWindow.xaml.cs` + همه View‌ها |
| ۴ | انتقال به View با RoutedEventArgs | پایین | راه‌حل آماده | `MainWindow.xaml.cs` |
| ۵ | `async void OnStartup` | متوسط | راه‌حل آماده | `App.xaml.cs` |
| ۶ | بررسی موجودی در پیش‌خرید | پایین | نیازی به اصلاح | — |
| ۷ | DbSeeder و MustChangePwd | پایین | نیازی به اصلاح | — |
| ۸ | InitializeServices و Loaded | متوسط | راه‌حل آماده | `MainWindow.xaml.cs` |

---

## توصیه

۱. **اولویت ۱:** باگ‌های ۱ و ۳ را اصلاح کنید (اولویت بالا).
۲. **اولویت ۲:** باگ‌های ۲، ۵ و ۸ را اصلاح کنید (اولویت متوسط).
۳. **اولویت ۳:** باگ ۴ را اصلاح کنید (اولویت پایین).
۴. پس از اصلاحات، تست‌ها را مجدداً اجرا کنید.
