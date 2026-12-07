using System.Text.Json;
using Asterism.Models;

namespace Asterism.Services;

public static class ConfigService
{
    public static string PortablePath => Path.Combine(AppContext.BaseDirectory, "config.json");

    public static string AppDataPath
    {
        get
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(root, "Asterism", "config.json");
        }
    }

    public static AppConfig Load()
    {
        foreach (string path in new[] { PortablePath, AppDataPath })
        {
            if (!File.Exists(path))
                continue;

            try
            {
                string json = File.ReadAllText(path);
                AppConfig? config = JsonSerializer.Deserialize(json, AppConfigJsonContext.Default.AppConfig);
                if (config == null)
                    continue;
                config.LoadedFrom = path;
                config.EnsureDefaults();
                if (config.FilePatterns.Count == 0)
                    ImportLegacyPatterns(config);
                config.EnsureDefaults();
                return config;
            }
            catch (JsonException)
            {
            }
            catch (IOException)
            {
            }
        }

        var fresh = new AppConfig();
        ImportLegacyPatterns(fresh);
        fresh.EnsureDefaults();
        return fresh;
    }

    public static void Save(AppConfig config)
    {
        config.EnsureDefaults();
        string json = JsonSerializer.Serialize(config, AppConfigJsonContext.Default.AppConfig);
        string primary = config.LoadedFrom ?? AppDataPath;
        if (TryWrite(primary, json))
        {
            config.LoadedFrom = primary;
            return;
        }

        if (!string.Equals(primary, PortablePath, StringComparison.OrdinalIgnoreCase) && TryWrite(PortablePath, json))
            config.LoadedFrom = PortablePath;
    }

    static bool TryWrite(string path, string json)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(path, json);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    static void ImportLegacyPatterns(AppConfig config)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "patternlist");
        if (!File.Exists(path))
            return;

        try
        {
            foreach (string line in File.ReadAllLines(path))
            {
                string trimmed = line.Trim();
                if (trimmed.Length > 0)
                    config.RememberPattern(trimmed);
            }
        }
        catch (IOException)
        {
        }
    }
}
