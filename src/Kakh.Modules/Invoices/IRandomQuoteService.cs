using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Kakh.Modules.Invoices;

/// <summary>
/// مدل بیت شعر
/// </summary>
public class PoemEntry
{
    public int Id { get; set; }
    public string Poet { get; set; } = string.Empty;
    public string PoetName { get; set; } = string.Empty;
    public string Verse { get; set; } = string.Empty;
    public string? Meaning { get; set; }
}

/// <summary>
/// مدل جمله اخلاقی
/// </summary>
public class QuoteEntry
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public string? Source { get; set; }
}

/// <summary>
/// سرویس انتخاب تصادفی بیت شعر یا جمله اخلاقی برای درج در فاکتور
/// - ۶۰ بیت شعر (۱۵ از هر شاعر: سعدی، حافظ، مولوی، خیام)
/// - ۵۰ جمله اخلاقی کوتاه
/// در هر فاکتور یا یک بیت شعر یا یک جمله به‌صورت تصادفی درج می‌شود.
/// </summary>
public interface IRandomQuoteService
{
    /// <summary>انتخاب تصادفی یک بیت شعر یا جمله</summary>
    Task<string> GetRandomQuoteAsync();

    /// <summary>انتخاب تصادفی فقط بیت شعر</summary>
    Task<PoemEntry?> GetRandomPoemAsync();

    /// <summary>انتخاب تصادفی فقط جمله اخلاقی</summary>
    Task<QuoteEntry?> GetRandomQuoteOnlyAsync();

    /// <summary>تعداد کل اشعار بارگذاری‌شده</summary>
    int PoemsCount { get; }

    /// <summary>تعداد کل جملات بارگذاری‌شده</summary>
    int QuotesCount { get; }
}

public class RandomQuoteService : IRandomQuoteService
{
    private readonly ILogger<RandomQuoteService> _logger;
    private readonly string _poemsPath;
    private readonly string _quotesPath;
    private readonly Random _random = new();

    private List<PoemEntry>? _poems;
    private List<QuoteEntry>? _quotes;
    private readonly object _lock = new();

    public int PoemsCount => _poems?.Count ?? 0;
    public int QuotesCount => _quotes?.Count ?? 0;

    public RandomQuoteService(ILogger<RandomQuoteService> logger, string poemsPath, string quotesPath)
    {
        _logger = logger;
        _poemsPath = poemsPath;
        _quotesPath = quotesPath;
    }

    public async Task<string> GetRandomQuoteAsync()
    {
        // ۵۰٪ شانس برای شعر، ۵۰٪ برای جمله (اگر هر دو موجود باشند)
        var hasPoems = await LoadPoemsIfNeededAsync();
        var hasQuotes = await LoadQuotesIfNeededAsync();

        if (!hasPoems && !hasQuotes)
            return "صداقت بهترین سیاست است."; // پیش‌فرض

        if (hasPoems && hasQuotes)
        {
            return _random.Next(2) == 0
                ? (await GetRandomPoemAsync())?.Verse ?? string.Empty
                : (await GetRandomQuoteOnlyAsync())?.Text ?? string.Empty;
        }

        if (hasPoems)
            return (await GetRandomPoemAsync())?.Verse ?? string.Empty;

        return (await GetRandomQuoteOnlyAsync())?.Text ?? string.Empty;
    }

    public async Task<PoemEntry?> GetRandomPoemAsync()
    {
        if (!await LoadPoemsIfNeededAsync() || _poems == null || _poems.Count == 0)
            return null;

        lock (_lock)
        {
            var index = _random.Next(_poems.Count);
            return _poems[index];
        }
    }

    public async Task<QuoteEntry?> GetRandomQuoteOnlyAsync()
    {
        if (!await LoadQuotesIfNeededAsync() || _quotes == null || _quotes.Count == 0)
            return null;

        lock (_lock)
        {
            var index = _random.Next(_quotes.Count);
            return _quotes[index];
        }
    }

    private async Task<bool> LoadPoemsIfNeededAsync()
    {
        if (_poems != null) return _poems.Count > 0;

        try
        {
            if (!File.Exists(_poemsPath))
            {
                _logger.LogWarning("Poems file not found: {Path}", _poemsPath);
                _poems = new List<PoemEntry>();
                return false;
            }

            var json = await File.ReadAllTextAsync(_poemsPath);
            var doc = JsonDocument.Parse(json);

            if (doc.RootElement.TryGetProperty("poems", out var poemsArray))
            {
                _poems = JsonSerializer.Deserialize<List<PoemEntry>>(poemsArray.GetRawText()) ?? new List<PoemEntry>();
            }
            else
            {
                _poems = JsonSerializer.Deserialize<List<PoemEntry>>(json) ?? new List<PoemEntry>();
            }

            _logger.LogInformation("Loaded {Count} poems from {Path}", _poems.Count, _poemsPath);
            return _poems.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load poems from {Path}", _poemsPath);
            _poems = new List<PoemEntry>();
            return false;
        }
    }

    private async Task<bool> LoadQuotesIfNeededAsync()
    {
        if (_quotes != null) return _quotes.Count > 0;

        try
        {
            if (!File.Exists(_quotesPath))
            {
                _logger.LogWarning("Quotes file not found: {Path}", _quotesPath);
                _quotes = new List<QuoteEntry>();
                return false;
            }

            var json = await File.ReadAllTextAsync(_quotesPath);
            var doc = JsonDocument.Parse(json);

            if (doc.RootElement.TryGetProperty("quotes", out var quotesArray))
            {
                _quotes = JsonSerializer.Deserialize<List<QuoteEntry>>(quotesArray.GetRawText()) ?? new List<QuoteEntry>();
            }
            else
            {
                _quotes = JsonSerializer.Deserialize<List<QuoteEntry>>(json) ?? new List<QuoteEntry>();
            }

            _logger.LogInformation("Loaded {Count} quotes from {Path}", _quotes.Count, _quotesPath);
            return _quotes.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load quotes from {Path}", _quotesPath);
            _quotes = new List<QuoteEntry>();
            return false;
        }
    }
}
