using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace FlyxBrowser.Models;

public class ProcessInfoItem : INotifyPropertyChanged
{
    private int _pid;
    private string _name = "";
    private string _type = "";
    private string _tabTitle = "";
    private double _memoryMb;
    private double _cpuPercent;
    private string _status = "Działa";
    private bool _canHibernate;

    public int Pid
    {
        get => _pid;
        set => SetField(ref _pid, value);
    }

    public string Name
    {
        get => _name;
        set => SetField(ref _name, value);
    }

    public string Type
    {
        get => _type;
        set => SetField(ref _type, value);
    }

    public string TabTitle
    {
        get => _tabTitle;
        set => SetField(ref _tabTitle, value);
    }

    public double MemoryMb
    {
        get => _memoryMb;
        set => SetField(ref _memoryMb, value);
    }

    public double CpuPercent
    {
        get => _cpuPercent;
        set => SetField(ref _cpuPercent, value);
    }

    public string Status
    {
        get => _status;
        set => SetField(ref _status, value);
    }

    public bool CanHibernate
    {
        get => _canHibernate;
        set => SetField(ref _canHibernate, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}
