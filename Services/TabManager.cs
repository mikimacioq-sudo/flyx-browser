using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using FlyxBrowser.Models;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace FlyxBrowser.Services;

public class TabManager
{
    private readonly FlyxShield _shield;
    private readonly ProcessSupervisor _supervisor;
    private readonly DispatcherTimer _inactivityTimer;

    public ObservableCollection<FlyxTab> Tabs { get; } = new();
    public FlyxTab? ActiveTab { get; private set; }

    public EcoMode CurrentEcoMode { get; set; } = EcoMode.Balanced;
    public CoreWebView2Environment? Environment { get; private set; }

    public event Action<FlyxTab?>? ActiveTabChanged;
    public event Action<FlyxTab>? TabCreated;
    public event Action<FlyxTab>? TabClosed;
    public event Action<FlyxTab>? TabWebViewRecreated;
    public event Action<string>? StatusNotice;

    /// <summary>
    /// Raised synchronously (on UI thread) just before EnsureCoreWebView2Async is called.
    /// MainWindow subscribes and adds the WebView2 to the visual tree.
    /// </summary>
    public event Action<Microsoft.Web.WebView2.Wpf.WebView2>? WebViewNeedsParent;

    public TabManager(FlyxShield shield, ProcessSupervisor supervisor)
    {
        _shield = shield;
        _supervisor = supervisor;

        _inactivityTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(10)
        };
        _inactivityTimer.Tick += OnInactivityCheck;
        _inactivityTimer.Start();
    }

    public async Task InitializeEnvironmentAsync()
    {
        if (Environment != null) return;

        App.Log("InitializeEnvironmentAsync starting...");
        string userDataFolder = Path.Combine(
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
            "FlyxBrowser",
            "UserData"
        );
        Directory.CreateDirectory(userDataFolder);

        // Hyper-optimized low memory browser arguments
        var options = new CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments =
                "--renderer-process-limit=4 " +
                "--disable-gpu-shader-disk-cache " +
                "--disable-background-networking " +
                "--disable-component-update " +
                "--disable-domain-reliability " +
                "--disable-sync " +
                "--disable-default-apps " +
                "--enable-features=IntensiveWakeUpThrottling,HighPriorityBackgroundThread,ParallelDownloading " +
                "--disable-features=Translate,OptimizationHints,MediaRouter,CalculateNativeWinOcclusion"
        };

        try
        {
            App.Log("Calling CoreWebView2Environment.CreateAsync...");
            Environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder, options);
            _supervisor.Environment = Environment;
            App.Log("CoreWebView2Environment.CreateAsync succeeded!");
        }
        catch (Exception ex)
        {
            App.Log($"CoreWebView2Environment.CreateAsync FAILED: {ex}");
            throw;
        }
    }

    public async Task<FlyxTab> CreateTabAsync(string initialUrl = "flyx://newtab", bool selectNow = true)
    {
        App.Log($"CreateTabAsync: initialUrl={initialUrl}");
        await InitializeEnvironmentAsync();

        var tab = new FlyxTab
        {
            Url = initialUrl,
            Title = initialUrl == "flyx://newtab" ? "Nowa karta" : "Ładowanie..."
        };

        App.Log("CreateTabAsync: SetupWebViewForTabAsync starting...");
        await SetupWebViewForTabAsync(tab);
        App.Log("CreateTabAsync: SetupWebViewForTabAsync finished!");

        Tabs.Add(tab);
        TabCreated?.Invoke(tab);

        if (selectNow || Tabs.Count == 1)
        {
            SelectTab(tab);
        }
        else
        {
            // Background tab starts in low memory mode
            if (tab.WebView?.CoreWebView2 != null)
            {
                tab.WebView.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
            }
        }

        return tab;
    }

    public async Task SetupWebViewForTabAsync(FlyxTab tab)
    {
        App.Log("SetupWebViewForTabAsync: creating new WebView2...");
        var webView = new WebView2();

        // Raise event BEFORE EnsureCoreWebView2Async so MainWindow adds it to the visual tree first.
        // This is REQUIRED for WebView2 to initialize correctly in WPF.
        WebViewNeedsParent?.Invoke(webView);
        App.Log("SetupWebViewForTabAsync: WebViewNeedsParent event raised - control must be in visual tree now");

        webView.CoreWebView2InitializationCompleted += (s, e) =>
        {
            App.Log($"CoreWebView2InitializationCompleted: IsSuccess={e.IsSuccess}, Ex={e.InitializationException}");
        };

        try
        {
            App.Log("SetupWebViewForTabAsync: EnsureCoreWebView2Async starting...");
            await webView.EnsureCoreWebView2Async(Environment);
            App.Log("SetupWebViewForTabAsync: EnsureCoreWebView2Async completed successfully!");
        }
        catch (Exception ex)
        {
            App.Log($"SetupWebViewForTabAsync CATCH: {ex}");
            throw;
        }

        var core = webView.CoreWebView2;

        // Configure settings for low overhead & security
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreDevToolsEnabled = true;
        core.Settings.AreDefaultContextMenusEnabled = true;

        // Block bloatware & trackers at network layer
        core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (s, e) =>
        {
            try
            {
                if (Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri))
                {
                    if (_shield.ShouldBlock(uri))
                    {
                        e.Response = Environment!.CreateWebResourceResponse(null, 204, "No Content", "");
                    }
                }
            }
            catch { }
        };

        // Navigation events
        core.NavigationStarting += (s, e) =>
        {
            tab.IsLoading = true;
            if (e.Uri.StartsWith("flyx://newtab", StringComparison.OrdinalIgnoreCase))
            {
                // Internal route handled
            }
        };

        core.NavigationCompleted += (s, e) =>
        {
            tab.IsLoading = false;
            tab.RendererPid = (int)core.BrowserProcessId;
            if (core.DocumentTitle != null && !string.IsNullOrWhiteSpace(core.DocumentTitle))
            {
                tab.Title = core.DocumentTitle;
            }
        };

        core.DocumentTitleChanged += (s, e) =>
        {
            if (!string.IsNullOrWhiteSpace(core.DocumentTitle))
            {
                tab.Title = core.DocumentTitle;
            }
        };

        core.SourceChanged += (s, e) =>
        {
            if (!string.IsNullOrEmpty(core.Source))
            {
                tab.Url = core.Source;
            }
        };

        // Handle links opening new windows
        core.NewWindowRequested += (s, e) =>
        {
            e.Handled = true;
            _ = Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                await CreateTabAsync(e.Uri, selectNow: true);
            });
        };

        // Detect audio to avoid hibernating music tabs
        core.IsDocumentPlayingAudioChanged += (s, e) =>
        {
            tab.IsAudioPlaying = core.IsDocumentPlayingAudio;
        };

        tab.WebView = webView;

        // Navigate to URL
        NavigateTab(tab, tab.Url);
    }

    public void NavigateTab(FlyxTab tab, string destination)
    {
        if (string.IsNullOrWhiteSpace(destination)) return;

        tab.Url = destination;

        if (tab.IsHibernated)
        {
            WakeUpTab(tab);
        }

        if (tab.WebView?.CoreWebView2 == null) return;

        if (destination.Equals("flyx://newtab", StringComparison.OrdinalIgnoreCase))
        {
            string htmlPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Views", "NewTabPage.html");
            if (File.Exists(htmlPath))
            {
                tab.WebView.CoreWebView2.Navigate(new Uri(htmlPath).AbsoluteUri);
            }
            else
            {
                tab.WebView.CoreWebView2.NavigateToString("<html><body style='background:#0a0e14;color:#fff;'><h1>Flyx Browser</h1></body></html>");
            }
        }
        else
        {
            string finalUrl = destination;
            if (finalUrl.Contains('.') && !finalUrl.Contains(' ') && !finalUrl.StartsWith("http://") && !finalUrl.StartsWith("https://"))
            {
                finalUrl = "https://" + finalUrl;
            }
            else if (!finalUrl.StartsWith("http://") && !finalUrl.StartsWith("https://") && !finalUrl.StartsWith("file://"))
            {
                finalUrl = "https://lite.duckduckgo.com/lite/?q=" + Uri.EscapeDataString(finalUrl);
            }

            tab.WebView.CoreWebView2.Navigate(finalUrl);
        }
    }

    public void SelectTab(FlyxTab tab)
    {
        if (ActiveTab == tab) return;

        if (ActiveTab != null)
        {
            ActiveTab.IsActive = false;
            // Lower memory target for previous tab
            if (ActiveTab.WebView?.CoreWebView2 != null && !ActiveTab.IsHibernated)
            {
                ActiveTab.WebView.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
            }
        }

        tab.IsActive = true;
        tab.LastActiveTime = DateTime.UtcNow;

        if (tab.IsHibernated)
        {
            WakeUpTab(tab);
        }
        else if (tab.WebView?.CoreWebView2 != null)
        {
            tab.WebView.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
        }

        ActiveTab = tab;
        ActiveTabChanged?.Invoke(tab);
    }

    public void CloseTab(FlyxTab tab)
    {
        int index = Tabs.IndexOf(tab);
        if (index < 0) return;

        bool wasActive = tab.IsActive;

        try
        {
            tab.WebView?.Dispose();
            tab.WebView = null;
        }
        catch { }

        Tabs.Remove(tab);
        TabClosed?.Invoke(tab);

        if (wasActive && Tabs.Count > 0)
        {
            int nextIndex = Math.Min(index, Tabs.Count - 1);
            SelectTab(Tabs[nextIndex]);
        }
        else if (Tabs.Count == 0)
        {
            _ = CreateTabAsync("flyx://newtab", true);
        }

        // Clean memory after tab closing
        MemoryOptimizer.DeepClean();
    }

    public async void HibernateTab(FlyxTab tab)
    {
        if (tab.IsHibernated || tab.IsActive || tab.IsAudioPlaying) return;

        tab.CachedTitleOnHibernate = tab.Title;
        tab.IsHibernated = true;

        if (CurrentEcoMode == EcoMode.UltraEco)
        {
            // Ultra-Eco: Completely dispose WebView, freeing 100% of renderer memory
            try
            {
                tab.WebView?.Dispose();
                tab.WebView = null;
            }
            catch { }
        }
        else
        {
            // Balanced: Suspend Chromium process
            if (tab.WebView?.CoreWebView2 != null)
            {
                try
                {
                    await tab.WebView.CoreWebView2.TrySuspendAsync();
                    if (tab.RendererPid.HasValue)
                    {
                        MemoryOptimizer.TrimProcess(tab.RendererPid.Value);
                    }
                }
                catch { }
            }
        }

        StatusNotice?.Invoke($"Karta \"{tab.Title}\" została uśpiona (0 MB RAM)");
    }

    public async void WakeUpTab(FlyxTab tab)
    {
        if (!tab.IsHibernated) return;

        tab.IsHibernated = false;
        tab.LastActiveTime = DateTime.UtcNow;

        if (tab.WebView == null)
        {
            // Re-create WebView for Ultra-Eco tab
            await SetupWebViewForTabAsync(tab);
            TabWebViewRecreated?.Invoke(tab);
        }
        else if (tab.WebView.CoreWebView2 != null)
        {
            try
            {
                tab.WebView.CoreWebView2.Resume();
                tab.WebView.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
            }
            catch { }
        }

        StatusNotice?.Invoke($"Karta \"{tab.Title}\" została wznowiona");
    }

    public void SleepAllInactive()
    {
        int count = 0;
        foreach (var tab in Tabs.Where(t => !t.IsActive && !t.IsHibernated && !t.IsAudioPlaying))
        {
            HibernateTab(tab);
            count++;
        }
        MemoryOptimizer.DeepClean();
        StatusNotice?.Invoke($"Uśpiono {count} kart w tle i oczyszczono pamięć");
    }

    private void OnInactivityCheck(object? sender, EventArgs e)
    {
        TimeSpan threshold = CurrentEcoMode switch
        {
            EcoMode.UltraEco => TimeSpan.FromSeconds(30),
            EcoMode.Balanced => TimeSpan.FromMinutes(2),
            EcoMode.Performance => TimeSpan.FromMinutes(15),
            _ => TimeSpan.FromMinutes(2)
        };

        var now = DateTime.UtcNow;
        foreach (var tab in Tabs.Where(t => !t.IsActive && !t.IsHibernated && !t.IsAudioPlaying))
        {
            if (now - tab.LastActiveTime >= threshold)
            {
                HibernateTab(tab);
            }
        }
    }
}
