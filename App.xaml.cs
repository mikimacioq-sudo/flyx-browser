using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace FlyxBrowser;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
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
    }

    private static void LogCrash(string source, Exception? ex)
    {
        try
        {
            string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log");
            File.AppendAllText(logPath, $"[{DateTime.UtcNow:O}] {source}:\n{ex?.ToString()}\n\n");
            MessageBox.Show($"Błąd aplikacji:\n{ex?.Message}\n\nSzczegóły w pliku crash.log", "Flyx Browser - Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch { }
    }
}
