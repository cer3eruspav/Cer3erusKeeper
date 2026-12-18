using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Cer3erusKeeper;

public sealed class AppSettings
{
    public string Language { get; set; } = "en";
    public string Theme { get; set; } = "light";
    public string BackupRoot { get; set; } = Path.Combine(AppContext.BaseDirectory, "Backups");
    public bool IncludeSharedDesktop { get; set; }
}

public static class SettingsStore
{
    private static readonly string SettingsPath = Path.Combine(AppContext.BaseDirectory, "settings.json");

    public static AppSettings Load()
    {
        if (!File.Exists(SettingsPath))
        {
            return new AppSettings();
        }

        var settings = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(
            File.ReadAllText(SettingsPath));
        if (settings is null)
        {
            throw new InvalidDataException("The settings file is empty or invalid.");
        }

        settings.Language = settings.Language.Equals("th", StringComparison.OrdinalIgnoreCase) ? "th" : "en";
        settings.Theme = settings.Theme.Equals("dark", StringComparison.OrdinalIgnoreCase) ? "dark" : "light";
        if (string.IsNullOrWhiteSpace(settings.BackupRoot))
        {
            settings.BackupRoot = Path.Combine(AppContext.BaseDirectory, "Backups");
        }
        return settings;
    }

    public static void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        var json = System.Text.Json.JsonSerializer.Serialize(settings, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });
        File.WriteAllText(SettingsPath, json);
    }
}

public sealed class DesktopItem : INotifyPropertyChanged
{
    private bool _selected = true;

    public required string Name { get; init; }
    public required string FullPath { get; init; }
    public required string SourceLabel { get; init; }
    public required string Category { get; init; }
    public required string FileType { get; init; }
    public string ShortcutType { get; init; } = string.Empty;
    public string ArchiveType => Category.Equals("Shortcuts", StringComparison.OrdinalIgnoreCase) &&
                                 !string.IsNullOrWhiteSpace(ShortcutType)
        ? ShortcutType
        : FileType;
    public required bool IsDirectory { get; init; }
    public long SizeBytes { get; init; }
    public string DisplayCategory { get; set; } = string.Empty;
    public string DisplaySource { get; set; } = string.Empty;
    public string DisplaySize { get; set; } = string.Empty;

    public bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value)
            {
                return;
            }
            _selected = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public sealed class ArchiveEntry
{
    public required string Name { get; set; }
    public required string Category { get; set; }
    public required string FileType { get; set; }
    public string ShortcutType { get; set; } = string.Empty;
    [JsonIgnore]
    public string ArchiveType => Category.Equals("Shortcuts", StringComparison.OrdinalIgnoreCase) &&
                                 !string.IsNullOrWhiteSpace(ShortcutType)
        ? ShortcutType
        : FileType;
    public required string SourceLabel { get; set; }
    public required string OriginalPath { get; set; }
    public required string ArchivePath { get; set; }
    public required bool IsDirectory { get; set; }
    public string Status { get; set; } = "Pending";
    public string? Error { get; set; }
}

public sealed class ArchiveManifest
{
    public int Version { get; set; } = 1;
    public DateTime CreatedAt { get; set; }
    public List<ArchiveEntry> Entries { get; set; } = [];
}

public sealed class ArchiveRun
{
    public required string DateKey { get; init; }
    public required string RunName { get; init; }
    public required string RunPath { get; init; }
    public required ArchiveManifest Manifest { get; init; }
    public int AvailableCount => Manifest.Entries.Count(entry => entry.Status != "Restored" && Exists(entry.ArchivePath, entry.IsDirectory));

    private static bool Exists(string path, bool isDirectory) => isDirectory ? Directory.Exists(path) : File.Exists(path);
}

public sealed class ArchiveDay
{
    public required string DateKey { get; init; }
    public required IReadOnlyList<ArchiveRun> Runs { get; init; }
    public int AvailableCount => Runs.Sum(run => run.AvailableCount);
    public IReadOnlyList<string> FileTypes => Runs
        .SelectMany(run => run.Manifest.Entries)
        .Where(entry => entry.Status != "Restored" && (File.Exists(entry.ArchivePath) || Directory.Exists(entry.ArchivePath)))
        .Select(entry => $"{entry.Category}|{entry.ArchiveType}")
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(fileType => fileType, StringComparer.OrdinalIgnoreCase)
        .ToArray();
    public string DisplayDate =>
        $"{DateTime.ParseExact(DateKey, "yyyy-MM-dd", null):d}  ·  {AvailableCount}";
}

public sealed record LanguageOption(string Code, string Label);
public sealed record RestoreScopeOption(string Code, string Label);
public sealed record CategoryOption(string Code, string Label);

public sealed class OperationSummary
{
    public int Moved { get; init; }
    public int Failed { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = [];
}
