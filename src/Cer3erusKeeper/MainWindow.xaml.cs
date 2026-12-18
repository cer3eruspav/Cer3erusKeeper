using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using Microsoft.Win32;

namespace Cer3erusKeeper;

public partial class MainWindow : Window
{
    private const string SupportWalletAddress = "TQSPCZAYQGe5pabMMToDpS2yQMWvXuQW";
    private readonly AppSettings _settings;
    private readonly ObservableCollection<DesktopItem> _desktopItems = [];
    private readonly ObservableCollection<ArchiveDay> _archiveDays = [];
    private GifAnimationPlayer? _operationAnimation;
    private bool _syncingSelectors;
    private string _currentPage = "home";

    public MainWindow(AppSettings settings, string initialPage)
    {
        InitializeComponent();
        _settings = settings;
        DesktopItemsList.ItemsSource = _desktopItems;
        ArchiveDaysList.ItemsSource = _archiveDays;
        SettingsLanguageBox.ItemsSource = new[]
        {
            new LanguageOption("en", "English"),
            new LanguageOption("th", "ไทย")
        };
        SettingsThemeBox.ItemsSource = new[]
        {
            new RestoreScopeOption("light", Localization.Get(_settings.Language, "light")),
            new RestoreScopeOption("dark", Localization.Get(_settings.Language, "dark"))
        };
        RestoreScopeBox.ItemsSource = new[]
        {
            new RestoreScopeOption("all", Localization.Get(_settings.Language, "restore_all")),
            new RestoreScopeOption("category", Localization.Get(_settings.Language, "restore_category"))
        };
        WalletAddressTextBox.Text = SupportWalletAddress;
        var supportQrPath = Path.Combine(AppContext.BaseDirectory, "Assets", "support-qr.png");
        if (!File.Exists(supportQrPath))
        {
            throw new FileNotFoundException("The support QR image is missing.", supportQrPath);
        }
        SupportQrImage.Source = new System.Windows.Media.Imaging.BitmapImage(new Uri(supportQrPath));
        IncludeSharedCheckBox.IsChecked = _settings.IncludeSharedDesktop;
        BackupPathTextBox.Text = _settings.BackupRoot;
        LoadWindowIcon();
        SyncSelectors();
        ApplyLocalization();
        SetPage(initialPage);
        Closed += (_, _) => _operationAnimation?.Dispose();
        Loaded += async (_, _) =>
        {
            if (_currentPage == "archive")
            {
                await ScanDesktopAsync();
            }
            else if (_currentPage == "restore")
            {
                await RefreshArchivesAsync();
            }
            await RefreshHomeAsync();
        };
    }

    private string Text(string key) => Localization.Get(_settings.Language, key);

    private DesktopArchiveService CreateService() => new(_settings.BackupRoot);

    private void SyncSelectors()
    {
        _syncingSelectors = true;
        SettingsLanguageBox.DisplayMemberPath = nameof(LanguageOption.Label);
        SettingsLanguageBox.SelectedValuePath = nameof(LanguageOption.Code);
        SettingsThemeBox.DisplayMemberPath = nameof(RestoreScopeOption.Label);
        SettingsThemeBox.SelectedValuePath = nameof(RestoreScopeOption.Code);
        RestoreScopeBox.DisplayMemberPath = nameof(RestoreScopeOption.Label);
        RestoreScopeBox.SelectedValuePath = nameof(RestoreScopeOption.Code);
        SettingsLanguageBox.SelectedValue = _settings.Language;
        SettingsThemeBox.SelectedValue = _settings.Theme;
        _syncingSelectors = false;
    }

    private void LoadWindowIcon()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Cer3erusTECH.ico");
        if (File.Exists(iconPath))
        {
            using var stream = File.OpenRead(iconPath);
            Icon = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }
    }

    private void ApplyLocalization()
    {
        HomeNavText.Text = Text("nav_home");
        ArchiveNavText.Text = Text("nav_archive");
        RestoreNavText.Text = Text("nav_restore");
        SettingsNavText.Text = Text("nav_settings");
        HomeTitle.Text = Text("home_title");
        HomeSubtitle.Text = Text("home_subtitle");
        ReviewDesktopButton.Content = Text("home_review");
        HomeArchiveTitle.Text = Text("home_archive_title");
        HomeArchiveBody.Text = Text("home_archive_body");
        DesktopCountLabel.Text = Text("home_archive_count");
        ArchiveCountLabel.Text = Text("home_saved_count");
        HomeRestoreTitle.Text = Text("home_restore_title");
        HomeRestoreBody.Text = Text("home_restore_body");
        HomeRestoreButton.Content = Text("nav_restore");
        HomeEmptyArchives.Text = Text("home_empty_archives");
        RecentArchivesHeading.Text = Text("archive_day");
        IncludeSharedLabel.Text = Text("include_shared");
        SharedDesktopNote.Text = Text("shared_note");
        SelectAllButton.Content = Text("select_all");
        ScanButton.Content = Text("scan");
        ItemNameHeader.Text = _settings.Language == "th" ? "ชื่อ" : "Name";
        CategoryHeader.Text = _settings.Language == "th" ? "ชนิดไฟล์ / ทางลัด" : "File or shortcut type";
        SizeHeader.Text = _settings.Language == "th" ? "ขนาด" : "Size";
        ArchiveEmptyText.Text = _desktopItems.Count == 0 ? Text("scan_first") : string.Empty;
        ArchiveSelectedButton.Content = Text("archive_selected");
        ArchiveDayLabel.Text = Text("archive_day");
        RestoreScopeLabel.Text = Text("restore_scope");
        RestoreHelpText.Text = _settings.Language == "th"
            ? "รายการจะถูกย้ายกลับไปยังตำแหน่งเดิมบนเดสก์ท็อป และจะไม่เขียนทับไฟล์ที่มีอยู่"
            : "Items are moved to their original desktop locations. Existing files are never overwritten.";
        RestoreSummaryHeading.Text = Text("archive_day");
        RestoreButton.Content = Text("restore_button");
        RestoreEmptyText.Text = Text("no_archives");
        LanguageLabel.Text = Text("language");
        ThemeLabel.Text = Text("theme");
        BackupLocationLabel.Text = Text("backup_location");
        BrowseBackupButton.Content = Text("browse");
        BackupLocationHint.Text = Text("install_location_hint");
        SaveSettingsButton.Content = Text("save_settings");
        SupportHeading.Text = Text("support_title");
        SupportSubtitle.Text = Text("support_subtitle");
        SupportAssetText.Text = Text("support_asset");
        WalletIdLabel.Text = Text("wallet_id");
        CopyWalletButton.Content = Text("copy_wallet");
        SupportNetworkNote.Text = Text("support_network_note");
        SettingsThemeBox.ItemsSource = new[]
        {
            new RestoreScopeOption("light", Text("light")),
            new RestoreScopeOption("dark", Text("dark"))
        };
        SettingsThemeBox.SelectedValue = _settings.Theme;
        UpdatePageHeader();
        UpdateSelectedCount();
        RefreshRestoreLabels();
    }

    private void SetPage(string page)
    {
        _currentPage = page is "archive" or "restore" or "settings" ? page : "home";
        HomeView.Visibility = _currentPage == "home" ? Visibility.Visible : Visibility.Collapsed;
        ArchiveView.Visibility = _currentPage == "archive" ? Visibility.Visible : Visibility.Collapsed;
        RestoreView.Visibility = _currentPage == "restore" ? Visibility.Visible : Visibility.Collapsed;
        SettingsView.Visibility = _currentPage == "settings" ? Visibility.Visible : Visibility.Collapsed;
        SetNavigationState(HomeNavButton, _currentPage == "home");
        SetNavigationState(ArchiveNavButton, _currentPage == "archive");
        SetNavigationState(RestoreNavButton, _currentPage == "restore");
        SetNavigationState(SettingsNavButton, _currentPage == "settings");
        UpdatePageHeader();
        if (IsLoaded && _currentPage == "archive")
        {
            _ = ScanDesktopAsync();
        }
        else if (IsLoaded && _currentPage == "restore")
        {
            _ = RefreshArchivesAsync();
        }
    }

    private void SetNavigationState(Button button, bool active)
    {
        button.Background = active
            ? (Brush)Application.Current.Resources["AccentSoftBrush"]
            : Brushes.Transparent;
        button.Foreground = active
            ? (Brush)Application.Current.Resources["AccentBrush"]
            : (Brush)Application.Current.Resources["PrimaryTextBrush"];
    }

    private void UpdatePageHeader()
    {
        var title = _currentPage switch
        {
            "archive" => Text("archive_title"),
            "restore" => Text("restore_title"),
            "settings" => Text("settings_title"),
            _ => Text("nav_home")
        };
        var subtitle = _currentPage switch
        {
            "archive" => Text("archive_subtitle"),
            "restore" => Text("restore_subtitle"),
            "settings" => Text("settings_subtitle"),
            _ => Text("home_subtitle")
        };
        PageHeading.Text = title;
        PageSubtitle.Text = subtitle;
    }

    private async Task RefreshHomeAsync()
    {
        try
        {
            var service = CreateService();
            var items = await service.ScanDesktopAsync(_settings.IncludeSharedDesktop);
            var days = await service.GetArchiveDaysAsync();
            DesktopCountText.Text = items.Count.ToString(CultureInfo.CurrentCulture);
            ArchiveCountText.Text = days.Sum(day => day.AvailableCount).ToString(CultureInfo.CurrentCulture);
            RecentArchivesList.ItemsSource = days.Take(4).ToArray();
            HomeEmptyArchives.Visibility = days.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception exception) when (IsDisplayableException(exception))
        {
            ShowError(exception.Message);
        }
    }

    private async Task ScanDesktopAsync()
    {
        ScanButton.IsEnabled = false;
        StatusText.Text = Text("scanning");
        try
        {
            var items = await CreateService().ScanDesktopAsync(_settings.IncludeSharedDesktop);
            _desktopItems.Clear();
            foreach (var item in items)
            {
                var categoryLabel = Text($"category_{item.Category}");
                var typeLabel = item.Category.Equals("Shortcuts", StringComparison.OrdinalIgnoreCase)
                    ? Localization.ShortcutTypeLabel(_settings.Language, item.ShortcutType)
                    : Localization.FileTypeLabel(_settings.Language, item.FileType);
                item.DisplayCategory = item.IsDirectory
                    ? categoryLabel
                    : $"{categoryLabel} · {typeLabel}";
                item.DisplaySource = Text($"source_{item.SourceLabel}");
                item.DisplaySize = FormatSize(item);
                item.PropertyChanged += DesktopItem_PropertyChanged;
                _desktopItems.Add(item);
            }
            ArchiveEmptyText.Text = items.Count == 0 ? Text("no_items") : string.Empty;
            ArchiveEmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            StatusText.Text = string.Format(CultureInfo.CurrentCulture, Text("scan_complete"), items.Count);
            UpdateSelectedCount();
            DesktopCountText.Text = items.Count.ToString(CultureInfo.CurrentCulture);
        }
        catch (Exception exception) when (IsDisplayableException(exception))
        {
            StatusText.Text = exception.Message;
            ShowError(exception.Message);
        }
        finally
        {
            ScanButton.IsEnabled = true;
        }
    }

    private async Task RefreshArchivesAsync()
    {
        try
        {
            var days = await CreateService().GetArchiveDaysAsync();
            _archiveDays.Clear();
            foreach (var day in days)
            {
                _archiveDays.Add(day);
            }

            ArchiveDayBox.ItemsSource = _archiveDays;
            ArchiveDayBox.DisplayMemberPath = nameof(ArchiveDay.DisplayDate);
            ArchiveDayBox.SelectedItem = _archiveDays.FirstOrDefault();
            RestoreEmptyText.Visibility = _archiveDays.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            RestoreSummaryCount.Text = _archiveDays.Count == 0
                ? Text("no_archives")
                : _settings.Language == "th"
                    ? $"มี {_archiveDays.Count} วันที่จัดเก็บ"
                    : $"{_archiveDays.Count} archive days";
            ArchiveCountText.Text = _archiveDays.Sum(day => day.AvailableCount).ToString(CultureInfo.CurrentCulture);
            RecentArchivesList.ItemsSource = _archiveDays.Take(4).ToArray();
            HomeEmptyArchives.Visibility = _archiveDays.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            RefreshRestoreLabels();
        }
        catch (Exception exception) when (IsDisplayableException(exception))
        {
            RestoreSummaryCount.Text = exception.Message;
            ShowError(exception.Message);
        }
    }

    private void RefreshRestoreLabels()
    {
        RestoreScopeBox.ItemsSource = new[]
        {
            new RestoreScopeOption("all", Text("restore_all")),
            new RestoreScopeOption("category", Text("restore_category"))
        };
        var selectedScope = RestoreScopeBox.SelectedValue?.ToString();
        RestoreScopeBox.SelectedValue = selectedScope is "category" ? "category" : "all";
        if (ArchiveDayBox.SelectedItem is ArchiveDay day)
        {
            var fileTypes = day.FileTypes.Select(code =>
            {
                var parts = code.Split('|', 2);
                var categoryLabel = Text($"category_{parts[0]}");
                var label = parts.Length < 2 || parts[1].Length == 0
                    ? categoryLabel
                    : $"{categoryLabel} · {(parts[0].Equals("Shortcuts", StringComparison.OrdinalIgnoreCase)
                        ? Localization.ShortcutTypeLabel(_settings.Language, parts[1])
                        : Localization.FileTypeLabel(_settings.Language, parts[1]))}";
                return new CategoryOption(code, label);
            }).ToArray();
            RestoreCategoryBox.ItemsSource = fileTypes;
            RestoreCategoryBox.SelectedValue = fileTypes.FirstOrDefault()?.Code;
        }
        else
        {
            RestoreCategoryBox.ItemsSource = Array.Empty<CategoryOption>();
        }

        RestoreCategoryBox.IsEnabled = RestoreScopeBox.SelectedValue?.ToString() == "category" &&
                                       RestoreCategoryBox.Items.Count > 0;
        RestoreButton.IsEnabled = _archiveDays.Count > 0;
        ArchiveDaysList.ItemsSource = _archiveDays;
        RestoreEmptyText.Visibility = _archiveDays.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateSelectedCount()
    {
        if (!IsInitialized)
        {
            return;
        }
        var count = _desktopItems.Count(item => item.Selected);
        SelectedCountText.Text = string.Format(CultureInfo.CurrentCulture, Text("selected_count"), count);
        ArchiveSelectedButton.IsEnabled = count > 0;
    }

    private string FormatSize(DesktopItem item)
    {
        if (item.IsDirectory)
        {
            return Text("kind_folder");
        }
        if (item.SizeBytes < 1024)
        {
            return $"{item.SizeBytes} {Text("bytes")}";
        }
        var size = item.SizeBytes / 1024d;
        if (size < 1024)
        {
            return $"{size:0.#} {Text("kilobytes")}";
        }
        size /= 1024;
        if (size < 1024)
        {
            return $"{size:0.#} {Text("megabytes")}";
        }
        return $"{size / 1024:0.#} {Text("gigabytes")}";
    }

    private void SavePreferences(bool showStatus)
    {
        try
        {
            _settings.BackupRoot = Path.GetFullPath(BackupPathTextBox.Text.Trim());
            _settings.IncludeSharedDesktop = IncludeSharedCheckBox.IsChecked == true;
            SettingsStore.Save(_settings);
            if (showStatus)
            {
                SettingsStatusText.Text = Text("settings_saved");
            }
        }
        catch (Exception exception) when (IsDisplayableException(exception))
        {
            SettingsStatusText.Text = exception.Message;
            ShowError(exception.Message);
        }
    }

    private void ShowOperationOverlay(string statusKey)
    {
        var fileName = _settings.Theme == "dark"
            ? "Cer3erusTECH_dark_rainbow_spin_slow.gif"
            : "Cer3erusTECH_rainbow_spin_slow.gif";
        var imagePath = Path.Combine(AppContext.BaseDirectory, "Assets", fileName);
        _operationAnimation?.Dispose();
        _operationAnimation = new GifAnimationPlayer(OperationImage, imagePath);
        OperationStatusText.Text = Text(statusKey);
        OperationOverlay.Visibility = Visibility.Visible;
        OperationOverlay.Focus();
        _operationAnimation.Start();
    }

    private void HideOperationOverlay()
    {
        _operationAnimation?.Dispose();
        _operationAnimation = null;
        OperationOverlay.Visibility = Visibility.Collapsed;
    }

    private void PersistSettings()
    {
        try
        {
            SettingsStore.Save(_settings);
        }
        catch (Exception exception) when (IsDisplayableException(exception))
        {
            SettingsStatusText.Text = exception.Message;
            ShowError(exception.Message);
        }
    }

    private void UpdateLanguage(string language)
    {
        _settings.Language = language == "th" ? "th" : "en";
        SettingsStatusText.Text = string.Empty;
        SyncSelectors();
        ApplyLocalization();
        foreach (var item in _desktopItems)
        {
            var categoryLabel = Text($"category_{item.Category}");
            item.DisplayCategory = item.IsDirectory
                ? categoryLabel
                : $"{categoryLabel} · {(item.Category.Equals("Shortcuts", StringComparison.OrdinalIgnoreCase)
                    ? Localization.ShortcutTypeLabel(_settings.Language, item.ShortcutType)
                    : Localization.FileTypeLabel(_settings.Language, item.FileType))}";
            item.DisplaySource = Text($"source_{item.SourceLabel}");
            item.DisplaySize = FormatSize(item);
        }
        RefreshRestoreLabels();
        PersistSettings();
    }

    private void UpdateTheme(string theme)
    {
        _settings.Theme = theme == "dark" ? "dark" : "light";
        ((App)Application.Current).ApplyTheme(_settings.Theme);
        SyncSelectors();
        ApplyLocalization();
        PersistSettings();
    }

    private void ShowError(string details)
    {
        MessageBox.Show(this, details, Text("error_title"), MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private static bool IsDisplayableException(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or InvalidOperationException or
            ArgumentException or System.Text.Json.JsonException or System.ComponentModel.Win32Exception or
            InvalidDataException or OperationCanceledException;

    private void DesktopItem_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DesktopItem.Selected))
        {
            UpdateSelectedCount();
        }
    }

    private void HomeNavButton_Click(object sender, RoutedEventArgs e) => SetPage("home");
    private void ArchiveNavButton_Click(object sender, RoutedEventArgs e) => SetPage("archive");
    private void RestoreNavButton_Click(object sender, RoutedEventArgs e) => SetPage("restore");
    private void SettingsNavButton_Click(object sender, RoutedEventArgs e) => SetPage("settings");

    private void ReviewDesktopButton_Click(object sender, RoutedEventArgs e) => SetPage("archive");
    private void HomeRestoreButton_Click(object sender, RoutedEventArgs e) => SetPage("restore");

    private async void ScanButton_Click(object sender, RoutedEventArgs e) => await ScanDesktopAsync();

    private async void IncludeSharedCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingSelectors || _currentPage != "archive")
        {
            return;
        }
        _settings.IncludeSharedDesktop = IncludeSharedCheckBox.IsChecked == true;
        PersistSettings();
        await ScanDesktopAsync();
    }

    private void SelectAllButton_Click(object sender, RoutedEventArgs e)
    {
        var select = _desktopItems.Any(item => !item.Selected);
        foreach (var item in _desktopItems)
        {
            item.Selected = select;
        }
        SelectAllButton.Content = Text(select ? "select_none" : "select_all");
    }

    private async void ArchiveSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = _desktopItems.Where(item => item.Selected).ToArray();
        if (selected.Length == 0)
        {
            StatusText.Text = Text("nothing_selected");
            return;
        }

        var body = string.Format(CultureInfo.CurrentCulture, Text("archive_confirm_body"), selected.Length);
        if (MessageBox.Show(this, body, Text("archive_confirm_title"),
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        ArchiveSelectedButton.IsEnabled = false;
        StatusText.Text = Text("archiving");
        try
        {
            ShowOperationOverlay("archiving");
            var summary = await CreateService().ArchiveAsync(selected, _settings.IncludeSharedDesktop);
            HideOperationOverlay();
            var message = summary.Failed == 0
                ? string.Format(CultureInfo.CurrentCulture, Text("success_archive"), summary.Moved)
                : string.Format(CultureInfo.CurrentCulture, Text("operation_partial"), summary.Moved, summary.Failed);
            StatusText.Text = message;
            if (summary.Errors.Count > 0)
            {
                ShowError($"{message}{Environment.NewLine}{Environment.NewLine}{string.Join(Environment.NewLine, summary.Errors)}");
            }
            await ScanDesktopAsync();
            await RefreshArchivesAsync();
            await RefreshHomeAsync();
        }
        catch (Exception exception) when (IsDisplayableException(exception))
        {
            HideOperationOverlay();
            StatusText.Text = exception.Message;
            ShowError(exception.Message);
        }
        finally
        {
            HideOperationOverlay();
            ArchiveSelectedButton.IsEnabled = _desktopItems.Any(item => item.Selected);
        }
    }

    private void ArchiveDayBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RestoreScopeBox is null)
        {
            return;
        }
        RefreshRestoreLabels();
        if (ArchiveDayBox.SelectedItem is ArchiveDay selectedDay)
        {
            ArchiveDaysList.SelectedItem = selectedDay;
        }
    }

    private void RestoreScopeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RestoreCategoryBox is null)
        {
            return;
        }
        RestoreCategoryBox.IsEnabled = RestoreScopeBox.SelectedValue?.ToString() == "category" &&
                                       RestoreCategoryBox.Items.Count > 0;
    }

    private void ArchiveDaysList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ArchiveDaysList.SelectedItem is ArchiveDay day && ArchiveDayBox.SelectedItem != day)
        {
            ArchiveDayBox.SelectedItem = day;
        }
    }

    private async void RestoreButton_Click(object sender, RoutedEventArgs e)
    {
        if (ArchiveDayBox.SelectedItem is not ArchiveDay day)
        {
            RestoreSummaryCount.Text = Text("select_archive_day");
            return;
        }

        var scope = RestoreScopeBox.SelectedValue?.ToString();
        var selection = scope == "category" ? RestoreCategoryBox.SelectedValue?.ToString() : null;
        if (scope == "category" && selection is null)
        {
            RestoreSummaryCount.Text = Text("select_category");
            return;
        }

        string? category = null;
        string? fileType = null;
        if (selection is not null)
        {
            var parts = selection.Split('|', 2);
            category = parts[0];
            fileType = parts.Length > 1 && parts[1].Length > 0 ? parts[1] : null;
        }

        var selectedEntries = day.Runs.SelectMany(run => run.Manifest.Entries)
            .Where(entry => entry.Status != "Restored" &&
                            (category is null || entry.Category.Equals(category, StringComparison.OrdinalIgnoreCase)) &&
                            (fileType is null || entry.ArchiveType.Equals(fileType, StringComparison.OrdinalIgnoreCase)) &&
                            (File.Exists(entry.ArchivePath) || Directory.Exists(entry.ArchivePath)))
            .ToArray();
        if (selectedEntries.Length == 0)
        {
            RestoreSummaryCount.Text = Text("no_archives");
            return;
        }

        var body = string.Format(CultureInfo.CurrentCulture, Text("restore_confirm_body"), selectedEntries.Length);
        if (MessageBox.Show(this, body, Text("restore_confirm_title"),
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        RestoreButton.IsEnabled = false;
        RestoreSummaryCount.Text = Text("restoring");
        try
        {
            ShowOperationOverlay("restoring");
            var summary = await CreateService().RestoreAsync(day, category, fileType);
            HideOperationOverlay();
            var message = summary.Failed == 0
                ? string.Format(CultureInfo.CurrentCulture, Text("success_restore"), summary.Moved)
                : string.Format(CultureInfo.CurrentCulture, Text("operation_partial"), summary.Moved, summary.Failed);
            RestoreSummaryCount.Text = message;
            if (summary.Errors.Count > 0)
            {
                ShowError($"{message}{Environment.NewLine}{Environment.NewLine}{string.Join(Environment.NewLine, summary.Errors)}");
            }
            await RefreshArchivesAsync();
            await RefreshHomeAsync();
        }
        catch (Exception exception) when (IsDisplayableException(exception))
        {
            HideOperationOverlay();
            RestoreSummaryCount.Text = exception.Message;
            ShowError(exception.Message);
        }
        finally
        {
            HideOperationOverlay();
            RestoreButton.IsEnabled = _archiveDays.Count > 0;
        }
    }

    private void SettingsLanguageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncingSelectors && SettingsLanguageBox.SelectedValue is string language &&
            language != _settings.Language)
        {
            UpdateLanguage(language);
        }
    }

    private void SettingsThemeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_syncingSelectors && SettingsThemeBox.SelectedValue is string theme &&
            theme != _settings.Theme)
        {
            UpdateTheme(theme);
        }
    }

    private void BrowseBackupButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = Text("backup_location"),
            InitialDirectory = Directory.Exists(BackupPathTextBox.Text)
                ? BackupPathTextBox.Text
                : AppContext.BaseDirectory,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) == true)
        {
            BackupPathTextBox.Text = dialog.FolderName;
        }
    }

    private void SaveSettingsButton_Click(object sender, RoutedEventArgs e) => SavePreferences(showStatus: true);

    private void CopyWalletButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(SupportWalletAddress);
            SettingsStatusText.Text = Text("wallet_copied");
        }
        catch (System.Runtime.InteropServices.COMException exception)
        {
            SettingsStatusText.Text = exception.Message;
            ShowError(exception.Message);
        }
    }
}
