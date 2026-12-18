using System.Windows;

namespace Cer3erusKeeper;

public partial class App : Application
{
    private AppSettings _settings = new();
    private string _initialPage = "home";

    private async void Application_Startup(object sender, StartupEventArgs e)
    {
        try
        {
            _settings = SettingsStore.Load();
            _initialPage = e.Args.FirstOrDefault()?.TrimStart('-').ToLowerInvariant() switch
            {
                "archive" => "archive",
                "restore" => "restore",
                _ => "home"
            };

            ApplyTheme(_settings.Theme);
            var splash = new SplashWindow(_settings.Theme);
            MainWindow = splash;
            splash.Show();
            await Task.Delay(TimeSpan.FromMilliseconds(1800));

            var window = new MainWindow(_settings, _initialPage);
            MainWindow = window;
            window.Show();
            splash.Close();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Cer3erusKeeper could not start.{Environment.NewLine}{Environment.NewLine}{exception.Message}",
                "Cer3erusKeeper",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    public void ApplyTheme(string theme)
    {
        var source = theme.Equals("dark", StringComparison.OrdinalIgnoreCase)
            ? "Themes/Dark.xaml"
            : "Themes/Light.xaml";
        Resources.MergedDictionaries.Clear();
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri(source, UriKind.Relative)
        });
    }
}
