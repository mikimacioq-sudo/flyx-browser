using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.Web.WebView2.Wpf;

namespace FlyxBrowser.Models;

public class FlyxTab : INotifyPropertyChanged
{
    private string _title = "Nowa karta";
    private string _url = "flyx://newtab";
    private bool _isActive = false;
    private bool _isHibernated = false;
    private bool _isLoading = false;
    private bool _isAudioPlaying = false;
    private double _memoryMb = 0;
    private double _cpuUsage = 0;
    private int? _rendererPid;

    public Guid Id { get; } = Guid.NewGuid();

    public string Title
    {
        get => _title;
        set => SetField(ref _title, value);
    }

    public string Url
    {
        get => _url;
        set => SetField(ref _url, value);
    }

    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (SetField(ref _isActive, value))
            {
                if (value)
                {
                    LastActiveTime = DateTime.UtcNow;
                }
            }
        }
    }

    public bool IsHibernated
    {
        get => _isHibernated;
        set => SetField(ref _isHibernated, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set => SetField(ref _isLoading, value);
    }

    public bool IsAudioPlaying
    {
        get => _isAudioPlaying;
        set => SetField(ref _isAudioPlaying, value);
    }

    public double MemoryMb
    {
        get => _memoryMb;
        set => SetField(ref _memoryMb, value);
    }

    public double CpuUsage
    {
        get => _cpuUsage;
        set => SetField(ref _cpuUsage, value);
    }

    public int? RendererPid
    {
        get => _rendererPid;
        set => SetField(ref _rendererPid, value);
    }

    public DateTime LastActiveTime { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Holds the active WebView2 WPF control. Can be null when hibernated in Ultra-Eco mode.
    /// </summary>
    public WebView2? WebView { get; set; }

    /// <summary>
    /// Saved scroll / position / title when hibernated.
    /// </summary>
    public string? CachedTitleOnHibernate { get; set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}
