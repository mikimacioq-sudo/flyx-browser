using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace FlyxBrowser;

public partial class App : Application
{
    private static readonly string AppLog = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.log");

    public static void Log(string msg)
    {
        try { File.AppendAllText(AppLog, $"[{DateTime.UtcNow:HH:mm:ss.fff}] {msg}\n"); } catch { }
    }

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
        Log("App.OnStartup finished");
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log($"App.OnExit called with code: {e.ApplicationExitCode}");
        base.OnExit(e);
    }

    private static void LogCrash(string source, Exception? ex)
    {
        try
        {
            Log($"CRASH ({source}): {ex}");
            string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log");
            File.AppendAllText(logPath, $"[{DateTime.UtcNow:O}] {source}:\n{ex?.ToString()}\n\n");
            MessageBox.Show($"Błąd aplikacji:\n{ex?.Message}\n\nSzczegóły w pliku crash.log", "Flyx Browser - Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch { }
    }
}
