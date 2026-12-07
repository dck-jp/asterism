using System.Text.Json.Serialization;

namespace Asterism.Models;

public sealed class AppConfig
{
    public bool ExitWithSavingDirectoryInfo { get; set; } = true;
    public string InitialDirectory { get; set; } = "";
    public int FileMaskNumber { get; set; } = 5;
    public int AlarmFileSize { get; set; } = 20;
    public string MaximumValue { get; set; } = "";
    public string MinimumValue { get; set; } = "";
    public bool ShowStrings { get; set; } = true;
    public bool EnablesOutOfRangeColor { get; set; }
    public byte OutOfRangeR { get; set; }
    public byte OutOfRangeG { get; set; }
    public byte OutOfRangeB { get; set; }
    public List<string> FilePatterns { get; set; } = [];
    public string CurrentPattern { get; set; } = "*.txt";
    public bool LoadAsXyz { get; set; }
    public int ZColumn { get; set; } = 3;
    public bool NearestNeighbor { get; set; } = true;
    public bool KeepAspect { get; set; }
    public bool ProfileAutoscale { get; set; } = true;
    public bool ProfileAntialias { get; set; }

    [JsonIgnore]
    public string? LoadedFrom { get; set; }

    public void EnsureDefaults()
    {
        if (FileMaskNumber < 1)
            FileMaskNumber = 1;
        if (AlarmFileSize < 1)
            AlarmFileSize = 1;
        if (ZColumn < 3)
            ZColumn = 3;
        FilePatterns ??= [];
        if (string.IsNullOrWhiteSpace(CurrentPattern))
            CurrentPattern = FilePatterns.Count > 0 ? FilePatterns[0] : "*.txt";
        if (FilePatterns.Count == 0)
            FilePatterns.Add(CurrentPattern);
    }

    public void RememberPattern(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
            return;

        FilePatterns.RemoveAll(p => string.Equals(p, pattern, StringComparison.OrdinalIgnoreCase));
        FilePatterns.Insert(0, pattern);
        int max = Math.Max(1, FileMaskNumber);
        while (FilePatterns.Count > max)
            FilePatterns.RemoveAt(FilePatterns.Count - 1);
        CurrentPattern = pattern;
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AppConfig))]
public partial class AppConfigJsonContext : JsonSerializerContext
{
}
