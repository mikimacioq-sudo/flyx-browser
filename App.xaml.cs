using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace FlyxBrowser;

public partial class App : Application
{
    private static readonly string AppLog    = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.log");
    private static readonly string SettingsDir  = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlyxBrowser");
    private static readonly string SettingsPath = Path.Combine(SettingsDir, "settings.json");

    public static bool IsCyberTheme { get; private set; } = false;

    protected override void OnStartup(StartupEventArgs e)
    {
        Log("App.OnStartup called");

        AppDomain.CurrentDomain.UnhandledException += (s, args) =>
        {
            LogCrash("AppDomain.UnhandledException", args.ExceptionObject as Exception);
        };

        DispatcherUnhandledException += (s, args) =>
        {
            LogCrash("DispatcherUnhandledException", args.Exception);
            args.Handled = true;
        };

        base.OnStartup(e);

        // Load saved theme preference
        LoadSettings();

        Log("App.OnStartup finished");
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log($"App.OnExit called with code: {e.ApplicationExitCode}");
        base.OnExit(e);
    }

    // ── Theme switching ───────────────────────────────────────────────────────

    public static void SwitchTheme(bool cyberDark)
    {
        IsCyberTheme = cyberDark;
        string themeFile = cyberDark ? "Themes/CyberDark.xaml" : "Themes/Minimal.xaml";

        var dict = Current.Resources.MergedDictionaries;
        dict.Clear();
        dict.Add(new ResourceDictionary { Source = new Uri(themeFile, UriKind.Relative) });

        SaveSettings();
        Log($"Theme switched to: {(cyberDark ? "CyberDark" : "Minimal")}");
    }

    // ── Persistence ───────────────────────────────────────────────────────────

    private static void LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return;
            string json = File.ReadAllText(SettingsPath);
            // Simple manual parse — no dependency on System.Text.Json attributes
            bool cyber = json.Contains("\"cyberTheme\":true");
            if (cyber) SwitchTheme(true);
        }
        catch (Exception ex)
        {
            Log($"LoadSettings failed: {ex.Message}");
        }
    }

    private static void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(SettingsDir);
            string json = $"{{\"cyberTheme\":{(IsCyberTheme ? "true" : "false")}}}";
            File.WriteAllText(SettingsPath, json);
        }
        catch (Exception ex)
        {
            Log($"SaveSettings failed: {ex.Message}");
        }
    }

    // ── Logging ───────────────────────────────────────────────────────────────

    public static void Log(string msg)
    {
        try { File.AppendAllText(AppLog, $"[{DateTime.UtcNow:HH:mm:ss.fff}] {msg}\n"); } catch { }
    }

    private static void LogCrash(string source, Exception? ex)
    {
        try
        {
            Log($"CRASH ({source}): {ex}");
            string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log");
            File.AppendAllText(logPath, $"[{DateTime.UtcNow:O}] {source}:\n{ex?.ToString()}\n\n");
            MessageBox.Show($"Błąd aplikacji:\n{ex?.Message}\n\nSzczegóły w pliku crash.log",
                            "Flyx Browser - Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch { }
    }
}
