using Kakh.Core.Localization;
using Kakh.Core.Logging;
using Kakh.Data.Entities;
using Kakh.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Kakh.Modules.Invoices;

/// <summary>
/// تولید PDF فاکتور با QuestPDF
///
/// ویژگی‌ها:
/// - اندازه A4 یا A5
/// - واترمارک لوگوی فروشگاه در پس‌زمینه
/// - مهر ابطال قرمز (در صورت ابطال)
/// - مهر پیش‌خرید سبز (در صورت پیش‌خرید)
/// - اطلاعات فروشگاه، شماره فاکتور، تاریخ شمسی، اقلام، مبالغ، بیت شعر
/// - مبلغ به حروف فارسی
/// - آدرس فروشگاه در پاورقی
/// </summary>
public class InvoicePdfGenerator
{
    private readonly Data.Context.KakhDbContext _dbContext;
    private readonly IPersianCalendarService _calendar;
    private readonly ILogger<InvoicePdfGenerator> _logger;

    static InvoicePdfGenerator()
    {
        // تنظیم مجوز QuestPDF (نسخه Community رایگان است)
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public InvoicePdfGenerator(
        Data.Context.KakhDbContext dbContext,
        IPersianCalendarService calendar,
        ILogger<InvoicePdfGenerator> logger)
    {
        _dbContext = dbContext;
        _calendar = calendar;
        _logger = logger;
    }

    /// <summary>
    /// تولید PDF فاکتور
    /// </summary>
    public async Task<byte[]> GenerateAsync(int invoiceId, PaperSize paperSize)
    {
        var invoice = await _dbContext.Invoices
            .Include(i => i.Customer)
            .Include(i => i.Items)
            .Include(i => i.Checks)
            .FirstOrDefaultAsync(i => i.Id == invoiceId);

        if (invoice == null)
            throw new ArgumentException($"Invoice {invoiceId} not found");

        var storeInfo = await _dbContext.StoreInfo.FirstOrDefaultAsync();

        var pageSize = paperSize == PaperSize.A4 ? PageSizes.A4 : PageSizes.A5;

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(pageSize);
                page.Margin(20);
                page.BackgroundFromColor(Colors.White);
                page.DefaultTextStyle(x => x.FontFamily("Vazirmatn").FontSize(10).DirectionFromRightToLeft());

                // واترمارک لوگو در پس‌زمینه
                page.Background().Element(content =>
                {
                    if (storeInfo?.LogoPath != null && File.Exists(storeInfo.LogoPath))
                    {
                        content.Image(storeInfo.LogoPath, ImageFit.Contain);
                    }
                });

                page.Content().Element(content => BuildContent(content, invoice, storeInfo));

                page.Footer().Element(content => BuildFooter(content, invoice, storeInfo));
            });
        });

        return document.GeneratePdf();
    }

    private void BuildContent(IContainer container, Invoice invoice, Data.Entities.StoreInfo? storeInfo)
    {
        container.Column(column =>
        {
            // عنوان فاکتور
            column.Item().Row(row =>
            {
                row.RelativeItem().Text(text =>
                {
                    text.Span("فاکتور فروش").FontSize(20).Bold();
                    if (invoice.IsVoided)
                        text.Span("  [ابطال شده]").FontColor(Colors.Red.Medium).Bold();
                    else if (invoice.Status == InvoiceStatus.Preorder)
                        text.Span("  [پیش‌خرید سفارشی]").FontColor(Colors.Green.Medium).Bold();
                });

                row.RelativeItem().AlignRight().Text(text =>
                {
                    text.Line($"شماره: {invoice.InvoiceNumber}").Bold();
                    text.Line($"تاریخ: {invoice.PersianYear}/{invoice.PersianMonth:00}/{invoice.PersianDay:00}");
                    text.Line($"ساعت: {invoice.IssueTime}");
                });
            });

            column.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten2);

            // اطلاعات فروشگاه و مشتری
            column.Item().Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text("فروشنده:").Bold();
                    col.Item().Text(storeInfo?.Name ?? "—");
                    col.Item().Text(storeInfo?.Address ?? "");
                    col.Item().Text($"تلفن: {storeInfo?.LandlinePhone ?? "—"}");
                });

                row.RelativeItem().Column(col =>
                {
                    col.Item().Text("خریدار:").Bold();
                    col.Item().Text($"{invoice.Customer.FirstName} {invoice.Customer.LastName}");
                    if (!string.IsNullOrEmpty(invoice.Customer.Mobile))
                        col.Item().Text($"موبایل: {invoice.Customer.Mobile}");
                });
            });

            column.Item().PaddingVertical(10);

            // جدول اقلام
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(3);  // نام کالا
                    columns.RelativeColumn(1);  // واحد
                    columns.RelativeColumn(1);  // تعداد
                    columns.RelativeColumn(2);  // قیمت واحد
                    columns.RelativeColumn(2);  // جمع کل
                });

                table.Header(header =>
                {
                    header.Cell().Text("نام کالا").Bold();
                    header.Cell().AlignCenter().Text("واحد").Bold();
                    header.Cell().AlignCenter().Text("تعداد").Bold();
                    header.Cell().AlignLeft().Text("قیمت واحد").Bold();
                    header.Cell().AlignLeft().Text("جمع کل").Bold();
                });

                foreach (var item in invoice.Items.OrderBy(i => i.DisplayOrder))
                {
                    table.Cell().Text(item.ProductName);
                    table.Cell().AlignCenter().Text(item.UnitName);
                    table.Cell().AlignCenter().Text($"{item.Quantity:0.##}");
                    table.Cell().AlignLeft().Text(AmountFormatter.Format(item.UnitPrice));
                    table.Cell().AlignLeft().Text(AmountFormatter.Format(item.LineTotal));
                }
            });

            column.Item().PaddingVertical(10);

            // جمع‌بندی
            column.Item().AlignLeft().Column(col =>
            {
                col.Item().Text($"جمع کل: {AmountFormatter.Format(invoice.SubTotal)} ریال");
                col.Item().Text($"ارزش افزوده ({invoice.VatPercent:0.##}%): {AmountFormatter.Format(invoice.VatAmount)} ریال");
                col.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten2);
                col.Item().Text($"مبلغ نهایی: {AmountFormatter.Format(invoice.TotalAmount)} ریال").Bold().FontSize(12);
                col.Item().Text($"مبلغ به حروف: {invoice.TotalText}").Italic().FontColor(Colors.Grey.Darken1);
                col.Item().Text($"دریافتی: {AmountFormatter.Format(invoice.ReceivedAmount)} ریال");
                col.Item().Text($"مانده: {AmountFormatter.Format(invoice.RemainingAmount)} ریال").FontColor(
                    invoice.RemainingAmount > 0 ? Colors.Red.Medium : Colors.Green.Medium);
            });

            column.Item().PaddingVertical(10);

            // نحوه پرداخت
            if (!string.IsNullOrEmpty(invoice.PaymentDescription))
            {
                column.Item().Column(col =>
                {
                    col.Item().Text("نحوه پرداخت:").Bold();
                    col.Item().Text(invoice.PaymentDescription);
                });
            }

            // بیت شعر یا جمله اخلاقی
            if (!string.IsNullOrEmpty(invoice.RandomQuote))
            {
                column.Item().PaddingVertical(15).AlignCenter().Text(invoice.RandomQuote)
                    .Italic().FontColor(Colors.Grey.Darken2).FontSize(11);
            }
        });
    }

    private void BuildFooter(IContainer container, Invoice invoice, Data.Entities.StoreInfo? storeInfo)
    {
        container.Column(column =>
        {
            column.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten2);
            column.Item().AlignCenter().Text(text =>
            {
                text.Line(storeInfo?.Name ?? "").Bold();
                if (!string.IsNullOrEmpty(storeInfo?.Address))
                    text.Line(storeInfo.Address);
                if (!string.IsNullOrEmpty(storeInfo?.LandlinePhone))
                    text.Line($"تلفن: {storeInfo.LandlinePhone}");
            });
            column.Item().AlignCenter().Text($"تولید شده در {_calendar.FormatDateTime(DateTime.Now)}")
                .FontSize(8).FontColor(Colors.Grey.Lighten1);
        });
    }
}
