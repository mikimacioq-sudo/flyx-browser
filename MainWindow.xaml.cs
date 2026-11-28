using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FlyxBrowser.Models;
using FlyxBrowser.Services;

namespace FlyxBrowser;

public partial class MainWindow : Window
{
    private readonly FlyxShield _shield;
    private readonly ProcessSupervisor _supervisor;
    private readonly TabManager _tabManager;
    private readonly DispatcherTimer _statsTimer;
    private readonly DispatcherTimer _toastTimer;

    public MainWindow()
    {
        App.Log("MainWindow constructor start");
        InitializeComponent();
        LoadBrandIcons();

        _shield = new FlyxShield();
        _supervisor = new ProcessSupervisor();
        _tabManager = new TabManager(_shield, _supervisor);

        TabsList.ItemsSource = _tabManager.Tabs;

        _tabManager.TabCreated += OnTabCreated;
        _tabManager.TabClosed += OnTabClosed;
        _tabManager.TabWebViewRecreated += OnTabWebViewRecreated;
        _tabManager.ActiveTabChanged += OnActiveTabChanged;
        _tabManager.StatusNotice += ShowToast;

        // Critical: add WebView2 to visual tree BEFORE EnsureCoreWebView2Async
        _tabManager.WebViewNeedsParent += wv =>
        {
            if (!WebContainerGrid.Children.Contains(wv))
            {
                WebContainerGrid.Children.Add(wv);
                wv.Visibility = Visibility.Collapsed;
                App.Log("WebViewNeedsParent: WebView2 added to WebContainerGrid");
            }
        };

        // Hook keyboard shortcuts
        PreviewKeyDown += OnWindowKeyDown;

        // Statistics refresh timer (every 1 second)
        _statsTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _statsTimer.Tick += OnStatsTick;
        _statsTimer.Start();

        // Toast auto-hide timer
        _toastTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        _toastTimer.Tick += (s, e) =>
        {
            _toastTimer.Stop();
            ToastBanner.Visibility = Visibility.Collapsed;
        };

        Loaded += OnWindowLoaded;
        App.Log("MainWindow constructor end");
    }

    private void LoadBrandIcons()
    {
        try
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string logoPath = Path.Combine(baseDir, "Assets", "logo.png");
            if (File.Exists(logoPath))
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(logoPath, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                Icon = bmp;
                BrandLogoImage.Source = bmp;
            }
            else
            {
                string icoPath = Path.Combine(baseDir, "Assets", "flyx.ico");
                if (File.Exists(icoPath))
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(icoPath, UriKind.Absolute);
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    Icon = bmp;
                }
            }
        }
        catch
        {
            // Failsafe: never crash on icon loading
        }
    }

    private async void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        App.Log("OnWindowLoaded start");
        try
        {
            await _tabManager.CreateTabAsync("flyx://newtab", selectNow: true);
            UpdateEcoButtonText();
            App.Log("OnWindowLoaded finished successfully");
        }
        catch (Exception ex)
        {
            App.Log($"OnWindowLoaded exception: {ex}");
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        App.Log("MainWindow.OnClosed called");
        base.OnClosed(e);
    }

    private void OnTabCreated(FlyxTab tab)
    {
        // WebView2 is already in WebContainerGrid (added via WebViewNeedsParent event).
        // Just set initial visibility.
        if (tab.WebView != null)
        {
            tab.WebView.Visibility = tab.IsActive ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void OnTabClosed(FlyxTab tab)
    {
        if (tab.WebView != null && WebContainerGrid.Children.Contains(tab.WebView))
        {
            WebContainerGrid.Children.Remove(tab.WebView);
        }
    }

    private void OnTabWebViewRecreated(FlyxTab tab)
    {
        if (tab.WebView != null && !WebContainerGrid.Children.Contains(tab.WebView))
        {
            WebContainerGrid.Children.Add(tab.WebView);
            tab.WebView.Visibility = tab.IsActive ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void OnActiveTabChanged(FlyxTab? tab)
    {
        // Hide all views
        foreach (UIElement child in WebContainerGrid.Children)
        {
            child.Visibility = Visibility.Collapsed;
        }

        if (tab == null)
        {
            UrlTextBox.Text = string.Empty;
            return;
        }

        // Show active view
        if (tab.WebView != null)
        {
            if (!WebContainerGrid.Children.Contains(tab.WebView))
            {
                WebContainerGrid.Children.Add(tab.WebView);
            }
            tab.WebView.Visibility = Visibility.Visible;
        }

        // Display user-friendly URL in omnibox
        UrlTextBox.Text = tab.Url.StartsWith("flyx://newtab", StringComparison.OrdinalIgnoreCase) ||
                          tab.Url.Contains("NewTabPage.html", StringComparison.OrdinalIgnoreCase)
            ? ""
            : tab.Url;

        StatusBarText.Text = $"Karta: {tab.Title} • Silnik Flyx (Niskie zużycie pamięci)";
    }

    private void OnStatsTick(object? sender, EventArgs e)
    {
        try
        {
            _supervisor.Refresh(_tabManager.Tabs);

            // Update top-bar pill
            LiveRamText.Text = $"{_supervisor.TotalRamMb:F0} MB";
            LiveCpuText.Text = $"{_supervisor.TotalCpuPercent:F1}%";

            // Update Task Manager Panel if visible
            if (TaskManagerPanel.Visibility == Visibility.Visible)
            {
                TmTotalRamText.Text = $"{_supervisor.TotalRamMb:F1} MB";
                TmTotalCpuText.Text = $"{_supervisor.TotalCpuPercent:F1}%";

                double estimatedChromeUsage = 180 + (_tabManager.Tabs.Count * 130);
                double savingsPercent = Math.Max(10, Math.Min(88, ((estimatedChromeUsage - _supervisor.TotalRamMb) / estimatedChromeUsage) * 100));
                TmSavingsText.Text = $"~{savingsPercent:F0}% ({Math.Max(0, estimatedChromeUsage - _supervisor.TotalRamMb):F0} MB)";

                TmBlockedText.Text = $"{_shield.BlockedRequestsCount} req";
                ProcessList.ItemsSource = null;
                ProcessList.ItemsSource = _supervisor.CurrentProcesses;
            }

            ShieldCounterText.Text = _shield.BlockedRequestsCount.ToString();
        }
        catch (Exception ex)
        {
            App.Log($"OnStatsTick exception: {ex.Message}");
        }
    }

    // ================= NAVIGATION HANDLERS =================

    private void OnUrlKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            NavigateCurrent();
        }
    }

    private void OnGoClicked(object sender, RoutedEventArgs e)
    {
        NavigateCurrent();
    }

    private void NavigateCurrent()
    {
        string target = UrlTextBox.Text.Trim();
        if (string.IsNullOrEmpty(target))
        {
            target = "flyx://newtab";
        }

        if (_tabManager.ActiveTab != null)
        {
            _tabManager.NavigateTab(_tabManager.ActiveTab, target);
        }
    }

    private void OnBackClicked(object sender, RoutedEventArgs e)
    {
        var core = _tabManager.ActiveTab?.WebView?.CoreWebView2;
        if (core != null && core.CanGoBack)
        {
            core.GoBack();
        }
    }

    private void OnForwardClicked(object sender, RoutedEventArgs e)
    {
        var core = _tabManager.ActiveTab?.WebView?.CoreWebView2;
        if (core != null && core.CanGoForward)
        {
            core.GoForward();
        }
    }

    private void OnRefreshClicked(object sender, RoutedEventArgs e)
    {
        _tabManager.ActiveTab?.WebView?.CoreWebView2?.Reload();
    }

    private void OnHomeClicked(object sender, RoutedEventArgs e)
    {
        if (_tabManager.ActiveTab != null)
        {
            _tabManager.NavigateTab(_tabManager.ActiveTab, "flyx://newtab");
        }
    }

    // ================= TAB BAR HANDLERS =================

    private void OnTabClicked(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is FlyxTab tab)
        {
            if (e.ChangedButton == MouseButton.Middle)
            {
                _tabManager.CloseTab(tab);
            }
            else
            {
                _tabManager.SelectTab(tab);
            }
        }
    }

    private void OnCloseTabClicked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is FlyxTab tab)
        {
            _tabManager.CloseTab(tab);
        }
    }

    private async void OnNewTabClicked(object sender, RoutedEventArgs e)
    {
        await _tabManager.CreateTabAsync("flyx://newtab", selectNow: true);
    }

    // ================= TOOLBAR & ACTIONS =================

    private void OnToggleShieldClicked(object sender, RoutedEventArgs e)
    {
        _shield.IsEnabled = !_shield.IsEnabled;
        ShieldStatusLabel.Text = _shield.IsEnabled ? "ON" : "OFF";
        ShieldStatusLabel.Foreground = _shield.IsEnabled
            ? (System.Windows.Media.Brush)FindResource("AccentGreenBrush")
            : (System.Windows.Media.Brush)FindResource("AccentRedBrush");

        ShowToast(_shield.IsEnabled
            ? "🛡️ Flyx Shield włączony: blokowanie bloatware aktywne"
            : "⚠️ Flyx Shield wyłączony");
    }

    private void OnCycleEcoModeClicked(object sender, RoutedEventArgs e)
    {
        _tabManager.CurrentEcoMode = _tabManager.CurrentEcoMode switch
        {
            EcoMode.Balanced => EcoMode.UltraEco,
            EcoMode.UltraEco => EcoMode.Performance,
            EcoMode.Performance => EcoMode.Balanced,
            _ => EcoMode.Balanced
        };

        UpdateEcoButtonText();
        ShowToast($"Tryb zmieniony na: {_tabManager.CurrentEcoMode}");
    }

    private void UpdateEcoButtonText()
    {
        switch (_tabManager.CurrentEcoMode)
        {
            case EcoMode.UltraEco:
                EcoButtonText.Text = "⚡ Ultra-Eco";
                LiveEcoModeText.Text = "⚡ Ultra";
                break;
            case EcoMode.Performance:
                EcoButtonText.Text = "🚀 Wydajność";
                LiveEcoModeText.Text = "🚀 Turbo";
                break;
            case EcoMode.Balanced:
            default:
                EcoButtonText.Text = "🌿 Zrównoważony";
                LiveEcoModeText.Text = "🌿 Eco";
                break;
        }
    }

    private void OnDeepCleanClicked(object sender, RoutedEventArgs e)
    {
        var childPids = _supervisor.GetAllChildPids();
        var (before, after) = MemoryOptimizer.DeepClean(childPids);
        double freedMb = Math.Max(0, (before - after) / (1024.0 * 1024.0));

        _supervisor.Refresh(_tabManager.Tabs);
        ShowToast($"🧹 Oczyszczono RAM! Zwolniono ~{freedMb:F0} MB pamięci");
    }

    private void OnSleepInactiveClicked(object sender, RoutedEventArgs e)
    {
        _tabManager.SleepAllInactive();
    }

    private void OnToggleTaskManagerClicked(object sender, RoutedEventArgs e)
    {
        // Close settings panel if open
        if (SettingsPanel.Visibility == Visibility.Visible)
            SettingsPanel.Visibility = Visibility.Collapsed;

        TaskManagerPanel.Visibility = TaskManagerPanel.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;

        if (TaskManagerPanel.Visibility == Visibility.Visible)
        {
            OnStatsTick(null, EventArgs.Empty);
        }
    }

    private void OnSettingsClicked(object sender, RoutedEventArgs e)
    {
        // Close task manager if open
        if (TaskManagerPanel.Visibility == Visibility.Visible)
            TaskManagerPanel.Visibility = Visibility.Collapsed;

        SettingsPanel.Visibility = SettingsPanel.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;

        if (SettingsPanel.Visibility == Visibility.Visible)
        {
            // Sync checkbox state
            CyberThemeCheckBox.IsChecked = App.IsCyberTheme;
        }
    }

    private void OnCyberThemeChanged(object sender, RoutedEventArgs e)
    {
        bool cyber = CyberThemeCheckBox.IsChecked == true;
        App.SwitchTheme(cyber);
    }

    private void OnTrimProcessClicked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is ProcessInfoItem item)
        {
            _supervisor.TrimProcess(item.Pid);
            ShowToast($"⚡ Oczyszczono pamięć procesu {item.Name} (PID: {item.Pid})");
            OnStatsTick(null, EventArgs.Empty);
        }
    }

    private void OnKillProcessClicked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is ProcessInfoItem item)
        {
            _supervisor.KillProcess(item.Pid);
            ShowToast($"🛑 Zakończono proces {item.Name} (PID: {item.Pid})");
            OnStatsTick(null, EventArgs.Empty);
        }
    }

    private void ShowToast(string message)
    {
        ToastMessageText.Text = message;
        ToastBanner.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    // ================= SHORTCUTS & WINDOW CONTROLS =================

    private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2)
        {
            OnMaximizeClicked(sender, e);
        }
        else if (e.ChangedButton == MouseButton.Left)
        {
            DragMove();
        }
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.T)
            {
                OnNewTabClicked(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.W)
            {
                if (_tabManager.ActiveTab != null)
                {
                    _tabManager.CloseTab(_tabManager.ActiveTab);
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.M)
            {
                OnDeepCleanClicked(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.H)
            {
                if (_tabManager.ActiveTab != null && !_tabManager.ActiveTab.IsHibernated)
                {
                    _tabManager.HibernateTab(_tabManager.ActiveTab);
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.L)
            {
                UrlTextBox.Focus();
                UrlTextBox.SelectAll();
                e.Handled = true;
            }
        }
        else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            if (e.Key == Key.E || e.Key == Key.Escape)
            {
                OnToggleTaskManagerClicked(this, new RoutedEventArgs());
                e.Handled = true;
            }
        }
        else if (e.Key == Key.F5)
        {
            OnRefreshClicked(this, new RoutedEventArgs());
            e.Handled = true;
        }
    }

    private void OnMinimizeClicked(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void OnMaximizeClicked(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;
            MaximizeIcon.Text = "▢";
        }
        else
        {
            WindowState = WindowState.Maximized;
            MaximizeIcon.Text = "❐";
        }
    }

    private void OnAppCloseClicked(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
