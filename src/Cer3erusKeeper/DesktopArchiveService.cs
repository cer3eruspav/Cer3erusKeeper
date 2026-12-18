using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Cer3erusKeeper;

public sealed class DesktopArchiveService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static readonly IReadOnlyDictionary<string, string[]> CategoryExtensions =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Shortcuts"] = [".lnk", ".url", ".website"],
            ["Images"] = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".svg", ".heic", ".tif", ".tiff", ".ico"],
            ["Documents"] = [".pdf", ".doc", ".docx", ".docm", ".xls", ".xlsx", ".xlsm", ".csv", ".ppt", ".pptx", ".pptm", ".txt", ".rtf", ".md", ".odt", ".ods", ".odp"],
            ["Data"] = [".json", ".jsonc", ".xml", ".yaml", ".yml", ".toml", ".ini", ".cfg", ".conf", ".log"],
            ["Videos"] = [".mp4", ".mkv", ".mov", ".avi", ".wmv", ".webm", ".m4v", ".mpeg", ".mpg"],
            ["Audio"] = [".mp3", ".wav", ".flac", ".aac", ".m4a", ".ogg", ".wma", ".opus"],
            ["Archives"] = [".zip", ".7z", ".rar", ".tar", ".gz", ".bz2", ".xz"],
            ["Installers"] = [".exe", ".msi", ".msix", ".appx", ".appxbundle", ".cab", ".msp", ".iso"],
            ["Scripts"] = [".ps1", ".psm1", ".psd1", ".bat", ".cmd", ".vbs", ".js", ".py", ".sh", ".reg", ".ahk"]
        };

    private readonly string _backupRoot;

    public DesktopArchiveService(string backupRoot)
    {
        _backupRoot = Path.GetFullPath(backupRoot);
    }

    public Task<IReadOnlyList<DesktopItem>> ScanDesktopAsync(bool includeShared) =>
        Task.Run<IReadOnlyList<DesktopItem>>(() => ScanDesktop(includeShared));

    public Task<IReadOnlyList<ArchiveDay>> GetArchiveDaysAsync() =>
        Task.Run<IReadOnlyList<ArchiveDay>>(GetArchiveDays);

    public Task<OperationSummary> ArchiveAsync(IReadOnlyList<DesktopItem> items, bool includeShared) =>
        Task.Run(() => Archive(items, includeShared));

    public Task<OperationSummary> RestoreAsync(ArchiveDay day, string? category, string? fileType) =>
        Task.Run(() => Restore(day, category, fileType));

    private IReadOnlyList<DesktopItem> ScanDesktop(bool includeShared)
    {
        var items = new List<DesktopItem>();
        foreach (var source in GetDesktopSources(includeShared))
        {
            if (!Directory.Exists(source.Path))
            {
                continue;
            }

            foreach (var path in Directory.EnumerateFileSystemEntries(source.Path))
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0)
                {
                    continue;
                }

                var isDirectory = (attributes & FileAttributes.Directory) != 0;
                var category = isDirectory ? "Folders" : GetCategory(Path.GetExtension(path));
                var size = isDirectory ? 0L : new FileInfo(path).Length;
                items.Add(new DesktopItem
                {
                    Name = Path.GetFileName(path),
                    FullPath = Path.GetFullPath(path),
                    SourceLabel = source.Label,
                    Category = category,
                    FileType = isDirectory ? string.Empty : GetFileType(Path.GetExtension(path)),
                    ShortcutType = !isDirectory && ShortcutClassifier.IsShortcut(path)
                        ? ShortcutClassifier.Classify(path)
                        : string.Empty,
                    IsDirectory = isDirectory,
                    SizeBytes = size
                });
            }
        }

        return items
            .OrderBy(item => item.SourceLabel, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private OperationSummary Archive(IReadOnlyList<DesktopItem> items, bool includeShared)
    {
        if (items.Count == 0)
        {
            return new OperationSummary();
        }

        EnsureBackupRootIsSafe(includeShared);
        Directory.CreateDirectory(_backupRoot);
        var now = DateTime.Now;
        var dateRoot = Path.Combine(_backupRoot, now.ToString("yyyy-MM-dd"));
        var runRoot = CreateUniqueRunPath(dateRoot, now);
        var manifestPath = Path.Combine(runRoot, "manifest.json");
        var allowedSources = GetDesktopSources(includeShared);
        var entries = items.Select(item =>
        {
            ValidateDesktopItem(item, allowedSources);
            var archiveDirectory = item.IsDirectory
                ? Path.Combine(runRoot, item.Category, item.SourceLabel)
                : Path.Combine(runRoot, item.Category, item.ArchiveType, item.SourceLabel);
            var archivePath = Path.Combine(archiveDirectory, item.Name);
            EnsurePathIsWithin(runRoot, archivePath);
            return new ArchiveEntry
            {
                Name = item.Name,
                Category = item.Category,
                FileType = item.FileType,
                ShortcutType = item.ShortcutType,
                SourceLabel = item.SourceLabel,
                OriginalPath = item.FullPath,
                ArchivePath = archivePath,
                IsDirectory = item.IsDirectory
            };
        }).ToList();
        var manifest = new ArchiveManifest { CreatedAt = now, Entries = entries };

        Directory.CreateDirectory(runRoot);
        SaveManifest(manifestPath, manifest);
        var moved = 0;
        var errors = new List<string>();
        foreach (var entry in manifest.Entries)
        {
            try
            {
                if (!Exists(entry.OriginalPath, entry.IsDirectory))
                {
                    throw new FileNotFoundException("The desktop item no longer exists.", entry.OriginalPath);
                }
                if (Exists(entry.ArchivePath, entry.IsDirectory))
                {
                    throw new IOException("An item with the same name already exists in the archive.");
                }

                Directory.CreateDirectory(Path.GetDirectoryName(entry.ArchivePath)!);
                MoveWithShell(entry.OriginalPath, entry.ArchivePath, entry.IsDirectory);
                entry.Status = "Archived";
                entry.Error = null;
                moved++;
            }
            catch (Exception exception) when (IsOperationException(exception))
            {
                entry.Status = "Failed";
                entry.Error = exception.Message;
                errors.Add($"{entry.Name}: {exception.Message}");
            }
            SaveManifest(manifestPath, manifest);
        }

        if (moved == 0 && errors.Count == manifest.Entries.Count)
        {
            PruneEmptyCategoryFolders(runRoot);
            File.Delete(manifestPath);
            if (!Directory.EnumerateFileSystemEntries(runRoot).Any())
            {
                Directory.Delete(runRoot);
            }
            if (Directory.Exists(dateRoot) && !Directory.EnumerateFileSystemEntries(dateRoot).Any())
            {
                Directory.Delete(dateRoot);
            }
        }

        return new OperationSummary
        {
            Moved = moved,
            Failed = errors.Count,
            Errors = errors
        };
    }

    private OperationSummary Restore(ArchiveDay day, string? category, string? fileType)
    {
        EnsureBackupRootIsSafe(includeShared: true);
        var moved = 0;
        var errors = new List<string>();
        var selectedRuns = day.Runs;
        foreach (var run in selectedRuns)
        {
            EnsurePathIsWithin(_backupRoot, run.RunPath);
            var manifestPath = Path.Combine(run.RunPath, "manifest.json");
            foreach (var entry in run.Manifest.Entries)
            {
                if (entry.Status == "Restored" ||
                    (category is not null && !entry.Category.Equals(category, StringComparison.OrdinalIgnoreCase)) ||
                    (fileType is not null && !entry.ArchiveType.Equals(fileType, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                try
                {
                    ValidateArchiveEntry(run.RunPath, entry);
                    if (!Exists(entry.ArchivePath, entry.IsDirectory))
                    {
                        if (Exists(entry.OriginalPath, entry.IsDirectory))
                        {
                            entry.Status = "Restored";
                            entry.Error = null;
                        }
                        else
                        {
                            throw new FileNotFoundException("The archived item could not be found.", entry.ArchivePath);
                        }
                    }
                    else if (Exists(entry.OriginalPath, entry.IsDirectory))
                    {
                        throw new IOException("The original desktop location already contains an item with this name.");
                    }
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(entry.OriginalPath)!);
                        MoveWithShell(entry.ArchivePath, entry.OriginalPath, entry.IsDirectory);
                        entry.Status = "Restored";
                        entry.Error = null;
                        moved++;
                    }
                }
                catch (Exception exception) when (IsOperationException(exception))
                {
                    entry.Status = "Failed";
                    entry.Error = exception.Message;
                    errors.Add($"{entry.Name}: {exception.Message}");
                }
                SaveManifest(manifestPath, run.Manifest);
            }

            PruneEmptyCategoryFolders(run.RunPath);
            if (run.Manifest.Entries.All(entry =>
                    entry.Status == "Restored" ||
                    (!Exists(entry.ArchivePath, entry.IsDirectory) && Exists(entry.OriginalPath, entry.IsDirectory))))
            {
                File.Delete(manifestPath);
                if (Directory.Exists(run.RunPath) && !Directory.EnumerateFileSystemEntries(run.RunPath).Any())
                {
                    Directory.Delete(run.RunPath);
                }
            }
        }

        var dateRoot = Path.Combine(_backupRoot, day.DateKey);
        if (Directory.Exists(dateRoot) && !Directory.EnumerateFileSystemEntries(dateRoot).Any())
        {
            Directory.Delete(dateRoot);
        }

        return new OperationSummary
        {
            Moved = moved,
            Failed = errors.Count,
            Errors = errors
        };
    }

    private IReadOnlyList<ArchiveDay> GetArchiveDays()
    {
        if (!Directory.Exists(_backupRoot))
        {
            return [];
        }

        var days = new List<ArchiveDay>();
        foreach (var dateRoot in Directory.EnumerateDirectories(_backupRoot))
        {
            var dateKey = Path.GetFileName(dateRoot);
            if (!DateTime.TryParseExact(dateKey, "yyyy-MM-dd", null,
                    System.Globalization.DateTimeStyles.None, out _))
            {
                continue;
            }

            var runs = new List<ArchiveRun>();
            foreach (var runRoot in Directory.EnumerateDirectories(dateRoot, "Run-*"))
            {
                var manifestPath = Path.Combine(runRoot, "manifest.json");
                if (!File.Exists(manifestPath))
                {
                    continue;
                }

                var manifest = JsonSerializer.Deserialize<ArchiveManifest>(
                    File.ReadAllText(manifestPath), JsonOptions)
                    ?? throw new InvalidDataException($"Archive manifest is empty: {manifestPath}");
                EnsurePathIsWithin(_backupRoot, runRoot);
                foreach (var entry in manifest.Entries)
                {
                    ValidateArchiveEntry(runRoot, entry);
                }
                runs.Add(new ArchiveRun
                {
                    DateKey = dateKey,
                    RunName = Path.GetFileName(runRoot),
                    RunPath = runRoot,
                    Manifest = manifest
                });
            }

            if (runs.Any(run => run.AvailableCount > 0))
            {
                days.Add(new ArchiveDay { DateKey = dateKey, Runs = runs });
            }
        }

        return days.OrderByDescending(day => day.DateKey, StringComparer.Ordinal).ToArray();
    }

    private void EnsureBackupRootIsSafe(bool includeShared)
    {
        var backup = NormalizePath(_backupRoot);
        foreach (var source in GetDesktopSources(includeShared))
        {
            var desktop = NormalizePath(source.Path);
            if (IsSameOrChild(backup, desktop) || IsSameOrChild(desktop, backup))
            {
                throw new InvalidOperationException(
                    "The drawer location overlaps a desktop folder. Choose a different location to avoid moving the archive into itself.");
            }
        }
    }

    private static void ValidateDesktopItem(DesktopItem item, IReadOnlyList<DesktopSource> allowedSources)
    {
        var fullPath = NormalizePath(item.FullPath);
        if (!string.Equals(Path.GetFileName(fullPath), item.Name, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Invalid desktop item name: {item.Name}");
        }
        if (!allowedSources.Any(source => IsSameOrChild(fullPath, NormalizePath(source.Path))))
        {
            throw new InvalidDataException($"The item is not inside an allowed desktop folder: {item.FullPath}");
        }
        var expectedCategory = item.IsDirectory ? "Folders" : GetCategory(Path.GetExtension(item.Name));
        var expectedFileType = item.IsDirectory ? string.Empty : GetFileType(Path.GetExtension(item.Name));
        var expectedShortcutType = !item.IsDirectory && ShortcutClassifier.IsShortcut(item.FullPath)
            ? ShortcutClassifier.Classify(item.FullPath)
            : string.Empty;
        if (!item.Category.Equals(expectedCategory, StringComparison.OrdinalIgnoreCase) ||
            !item.FileType.Equals(expectedFileType, StringComparison.OrdinalIgnoreCase) ||
            !item.ShortcutType.Equals(expectedShortcutType, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"The file type metadata does not match the desktop item: {item.Name}");
        }
        if (item.SourceLabel is not ("User Desktop" or "Shared Desktop"))
        {
            throw new InvalidDataException($"Unknown desktop source: {item.SourceLabel}");
        }
    }

    private static void ValidateArchiveEntry(string runRoot, ArchiveEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.Name) ||
            !string.Equals(Path.GetFileName(entry.Name), entry.Name, StringComparison.Ordinal) ||
            (entry.SourceLabel is not ("User Desktop" or "Shared Desktop")))
        {
            throw new InvalidDataException("The archive contains an invalid entry.");
        }

        var expectedCategory = entry.IsDirectory ? "Folders" : GetCategory(Path.GetExtension(entry.Name));
        var expectedFileType = entry.IsDirectory ? string.Empty : GetFileType(Path.GetExtension(entry.Name));
        var isShortcut = !entry.IsDirectory && ShortcutClassifier.IsShortcut(entry.Name);
        if (!entry.Category.Equals(expectedCategory, StringComparison.OrdinalIgnoreCase) ||
            !entry.FileType.Equals(expectedFileType, StringComparison.OrdinalIgnoreCase) ||
            (isShortcut && !string.IsNullOrEmpty(entry.ShortcutType) && !ShortcutClassifier.IsKnownType(entry.ShortcutType)) ||
            (!isShortcut && !string.IsNullOrEmpty(entry.ShortcutType)))
        {
            throw new InvalidDataException($"The file type does not match its archive entry: {entry.Name}");
        }

        EnsurePathIsWithin(runRoot, entry.ArchivePath);
        var expectedDirectory = entry.IsDirectory
            ? Path.Combine(runRoot, entry.Category, entry.SourceLabel)
            : Path.Combine(runRoot, entry.Category, entry.ArchiveType, entry.SourceLabel);
        var expectedPath = Path.Combine(expectedDirectory, entry.Name);
        if (!string.Equals(NormalizePath(expectedPath), NormalizePath(entry.ArchivePath), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"The archive path does not match its manifest entry: {entry.Name}");
        }

        var desktopRoots = GetDesktopSources(includeShared: true).Select(source => NormalizePath(source.Path));
        if (!desktopRoots.Any(root => IsSameOrChild(NormalizePath(entry.OriginalPath), root)))
        {
            throw new InvalidDataException($"The restore path is outside a desktop folder: {entry.OriginalPath}");
        }
    }

    private static void PruneEmptyCategoryFolders(string runRoot)
    {
        if (!Directory.Exists(runRoot))
        {
            return;
        }

        foreach (var categoryRoot in Directory.EnumerateDirectories(runRoot))
        {
            if (Path.GetFileName(categoryRoot).Equals("Folders", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var sourceRoot in Directory.EnumerateDirectories(categoryRoot))
                {
                    if (!Directory.EnumerateFileSystemEntries(sourceRoot).Any())
                    {
                        Directory.Delete(sourceRoot);
                    }
                }
            }
            else
            {
                foreach (var typeRoot in Directory.EnumerateDirectories(categoryRoot))
                {
                    foreach (var sourceRoot in Directory.EnumerateDirectories(typeRoot))
                    {
                        if (!Directory.EnumerateFileSystemEntries(sourceRoot).Any())
                        {
                            Directory.Delete(sourceRoot);
                        }
                    }
                    if (!Directory.EnumerateFileSystemEntries(typeRoot).Any())
                    {
                        Directory.Delete(typeRoot);
                    }
                }
            }
            if (!Directory.EnumerateFileSystemEntries(categoryRoot).Any())
            {
                Directory.Delete(categoryRoot);
            }
        }
    }

    private static void MoveWithShell(string sourcePath, string destinationPath, bool isDirectory)
    {
        var destinationDirectory = Path.GetDirectoryName(destinationPath)
            ?? throw new InvalidOperationException("The destination folder is invalid.");
        Directory.CreateDirectory(destinationDirectory);
        if (Exists(destinationPath, isDirectory))
        {
            throw new IOException("The destination already exists; it will not be overwritten.");
        }

        var operation = new ShellFileOperation
        {
            Function = FileOperationMove,
            From = sourcePath + '\0' + '\0',
            To = destinationDirectory + '\0' + '\0',
            Flags = FileOperationSilent | FileOperationNoConfirmMkdir | FileOperationNoErrorUi
        };
        var result = SHFileOperation(ref operation);
        if (result != 0)
        {
            throw new Win32Exception(result, new System.ComponentModel.Win32Exception(result).Message);
        }
        if (operation.Aborted)
        {
            throw new OperationCanceledException("Windows canceled the move operation.");
        }

        if (Exists(sourcePath, isDirectory) || !Exists(destinationPath, isDirectory))
        {
            throw new IOException("Windows did not complete the move as expected.");
        }
    }

    private static string CreateUniqueRunPath(string dateRoot, DateTime now)
    {
        var name = $"Run-{now:HHmmssfff}";
        var path = Path.Combine(dateRoot, name);
        var suffix = 1;
        while (Directory.Exists(path))
        {
            path = Path.Combine(dateRoot, $"{name}-{suffix++}");
        }
        return path;
    }

    private static string GetCategory(string extension)
    {
        foreach (var group in CategoryExtensions)
        {
            if (group.Value.Contains(extension, StringComparer.OrdinalIgnoreCase))
            {
                return group.Key;
            }
        }
        return "Other";
    }

    private static string GetFileType(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return "No extension";
        }

        var normalized = extension.TrimStart('.').ToUpperInvariant();
        var safe = new string(normalized.Select(character =>
            char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '_').ToArray());
        return safe.Length == 0 ? "No extension" : safe;
    }

    private static IReadOnlyList<DesktopSource> GetDesktopSources(bool includeShared)
    {
        var user = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (string.IsNullOrWhiteSpace(user) || !Directory.Exists(user))
        {
            throw new DirectoryNotFoundException("The current user's desktop folder could not be found.");
        }

        var sources = new List<DesktopSource> { new("User Desktop", Path.GetFullPath(user)) };
        var shared = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
        if (includeShared &&
            !string.IsNullOrWhiteSpace(shared) &&
            Directory.Exists(shared) &&
            !sources.Any(source => string.Equals(source.Path, shared, StringComparison.OrdinalIgnoreCase)))
        {
            sources.Add(new DesktopSource("Shared Desktop", Path.GetFullPath(shared)));
        }
        return sources;
    }

    private static bool Exists(string path, bool isDirectory) => isDirectory ? Directory.Exists(path) : File.Exists(path);

    private static bool IsOperationException(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException or
            OperationCanceledException or FileNotFoundException or DirectoryNotFoundException;

    private static string NormalizePath(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static bool IsSameOrChild(string path, string parent)
    {
        if (string.Equals(path, parent, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        return path.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static void EnsurePathIsWithin(string parent, string path)
    {
        var normalizedParent = NormalizePath(parent);
        var normalizedPath = NormalizePath(path);
        if (!IsSameOrChild(normalizedPath, normalizedParent))
        {
            throw new InvalidDataException($"The path is outside its expected folder: {path}");
        }
    }

    private static void SaveManifest(string path, ArchiveManifest manifest)
    {
        var temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(manifest, JsonOptions));
        File.Move(temporaryPath, path, overwrite: true);
    }

    private sealed record DesktopSource(string Label, string Path);

    private const uint FileOperationMove = 0x0001;
    private const ushort FileOperationSilent = 0x0004;
    private const ushort FileOperationNoConfirmMkdir = 0x0200;
    private const ushort FileOperationNoErrorUi = 0x0400;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileOperation
    {
        public IntPtr Owner;
        public uint Function;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string From;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string To;
        public ushort Flags;
        [MarshalAs(UnmanagedType.Bool)]
        public bool Aborted;
        public IntPtr NameMappings;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? ProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")]
    private static extern int SHFileOperation(ref ShellFileOperation operation);
}
