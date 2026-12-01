using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Kakh.Core.Configuration;

/// <summary>
/// بارگذار فایل پیکربندی فروشگاه
/// فایل store.config.json در مسیر ریشه برنامه قرار دارد و در زمان اجرا بارگذاری می‌شود.
/// </summary>
public interface IStoreConfigLoader
{
    StoreConfig Load();
    StoreConfig LoadFrom(string path);
    void Save(StoreConfig config);
    void SaveTo(StoreConfig config, string path);
}

public class StoreConfigLoader : IStoreConfigLoader
{
    private readonly ILogger<StoreConfigLoader> _logger;
    private readonly string _defaultPath;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public StoreConfigLoader(ILogger<StoreConfigLoader> logger, string defaultPath)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _defaultPath = defaultPath ?? throw new ArgumentNullException(nameof(defaultPath));
    }

    public StoreConfig Load() => LoadFrom(_defaultPath);

    public StoreConfig LoadFrom(string path)
    {
        if (!File.Exists(path))
        {
            _logger.LogWarning("Config file not found at {Path}. Creating default config.", path);
            var defaultConfig = new StoreConfig();
            SaveTo(defaultConfig, path);
            return defaultConfig;
        }

        var json = File.ReadAllText(path);
        var config = JsonSerializer.Deserialize<StoreConfig>(json, JsonOptions);

        if (config == null)
        {
            _logger.LogError("Failed to deserialize config from {Path}. Using default.", path);
            return new StoreConfig();
        }

        _logger.LogInformation("Config loaded from {Path}", path);
        return config;
    }

    public void Save(StoreConfig config) => SaveTo(config, _defaultPath);

    public void SaveTo(StoreConfig config, string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(path, json);
        _logger.LogInformation("Config saved to {Path}", path);
    }
}
