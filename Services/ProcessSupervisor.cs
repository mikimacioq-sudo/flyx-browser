using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using FlyxBrowser.Models;
using Microsoft.Web.WebView2.Core;

namespace FlyxBrowser.Services;

public class ProcessSupervisor
{
    private readonly Dictionary<int, (TimeSpan CpuTime, DateTime SampleTime)> _cpuSamples = new();

    public CoreWebView2Environment? Environment { get; set; }

    public double TotalRamMb { get; private set; }
    public double TotalCpuPercent { get; private set; }
    public int ActiveProcessesCount { get; private set; }

    public List<ProcessInfoItem> CurrentProcesses { get; private set; } = new();

    public event Action? StatsUpdated;

    public void Refresh(IReadOnlyCollection<FlyxTab> tabs)
    {
        var items = new List<ProcessInfoItem>();
        double sumRam = 0;
        double sumCpu = 0;
        var now = DateTime.UtcNow;

        // 1. Host WPF Shell process
        try
        {
            using var host = Process.GetCurrentProcess();
            double ram = host.WorkingSet64 / (1024.0 * 1024.0);
            double cpu = CalculateCpu(host.Id, host.TotalProcessorTime, now);

            sumRam += ram;
            sumCpu += cpu;

            items.Add(new ProcessInfoItem
            {
                Pid = host.Id,
                Name = "Flyx Shell (Host UI)",
                Type = "Interfejs Główny",
                TabTitle = "Natywny interfejs WPF",
                MemoryMb = Math.Round(ram, 1),
                CpuPercent = Math.Round(cpu, 1),
                Status = "Aktywny",
                CanHibernate = false
            });
        }
        catch { }

        // 2. Child WebView2 processes
        if (Environment != null)
        {
            try
            {
                var processInfos = Environment.GetProcessInfos();
                ActiveProcessesCount = processInfos.Count + 1;

                foreach (var info in processInfos)
                {
                    try
                    {
                        using var proc = Process.GetProcessById(info.ProcessId);
                        if (proc.HasExited) continue;

                        double ram = proc.WorkingSet64 / (1024.0 * 1024.0);
                        double cpu = CalculateCpu(proc.Id, proc.TotalProcessorTime, now);

                        sumRam += ram;
                        sumCpu += cpu;

                        string typeName = info.Kind switch
                        {
                            CoreWebView2ProcessKind.Browser => "Silnik Przeglądarki (Core)",
                            CoreWebView2ProcessKind.Renderer => "Renderer (Karta)",
                            CoreWebView2ProcessKind.Gpu => "Akceleracja GPU",
                            CoreWebView2ProcessKind.Utility => "Narzędziowy (Sieć/Dźwięk)",
                            _ => info.Kind.ToString()
                        };

                        // Match renderer with tab if possible
                        var matchingTab = tabs.FirstOrDefault(t => t.RendererPid == info.ProcessId);
                        string tabTitle = matchingTab?.Title ?? (info.Kind == CoreWebView2ProcessKind.Renderer ? "Karta w tle" : "Zasób współdzielony");

                        if (matchingTab != null)
                        {
                            matchingTab.MemoryMb = Math.Round(ram, 1);
                            matchingTab.CpuUsage = Math.Round(cpu, 1);
                        }

                        items.Add(new ProcessInfoItem
                        {
                            Pid = info.ProcessId,
                            Name = $"WebView2 ({info.Kind})",
                            Type = typeName,
                            TabTitle = tabTitle,
                            MemoryMb = Math.Round(ram, 1),
                            CpuPercent = Math.Round(cpu, 1),
                            Status = (matchingTab?.IsHibernated == true) ? "💤 Uśpiony" : "Aktywny",
                            CanHibernate = info.Kind == CoreWebView2ProcessKind.Renderer
                        });
                    }
                    catch
                    {
                        // Process may have exited or access denied
                    }
                }
            }
            catch { }
        }

        TotalRamMb = Math.Round(sumRam, 1);
        TotalCpuPercent = Math.Round(sumCpu, 1);
        CurrentProcesses = items;

        StatsUpdated?.Invoke();
    }

    private double CalculateCpu(int pid, TimeSpan totalProcessorTime, DateTime sampleTime)
    {
        if (!_cpuSamples.TryGetValue(pid, out var prev))
        {
            _cpuSamples[pid] = (totalProcessorTime, sampleTime);
            return 0.0;
        }

        _cpuSamples[pid] = (totalProcessorTime, sampleTime);

        var elapsedCpu = totalProcessorTime - prev.CpuTime;
        var elapsedWall = sampleTime - prev.SampleTime;

        if (elapsedWall.TotalMilliseconds <= 0) return 0.0;

        double usage = (elapsedCpu.TotalMilliseconds / (elapsedWall.TotalMilliseconds * System.Environment.ProcessorCount)) * 100.0;
        return Math.Max(0.0, Math.Min(100.0, usage));
    }

    public void KillProcess(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            if (!p.HasExited)
            {
                p.Kill(true);
            }
        }
        catch { }
    }

    public void TrimProcess(int pid)
    {
        MemoryOptimizer.TrimProcess(pid);
    }

    public IEnumerable<int> GetAllChildPids()
    {
        if (Environment == null) return Enumerable.Empty<int>();
        try
        {
            return Environment.GetProcessInfos().Select(p => p.ProcessId).ToList();
        }
        catch
        {
            return Enumerable.Empty<int>();
        }
    }
}
