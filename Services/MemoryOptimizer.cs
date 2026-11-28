using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FlyxBrowser.Services;

public static class MemoryOptimizer
{
    [DllImport("psapi.dll", SetLastError = true)]
    private static extern int EmptyWorkingSet(IntPtr hwProc);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

    /// <summary>
    /// Flushes working set for the current host process and any provided process IDs (e.g. WebView2 renderers).
    /// </summary>
    public static (long beforeBytes, long afterBytes) DeepClean(IEnumerable<int>? extraProcessIds = null)
    {
        long beforeBytes = 0;
        var pids = new HashSet<int>();

        try
        {
            var hostProc = Process.GetCurrentProcess();
            pids.Add(hostProc.Id);
            beforeBytes += hostProc.WorkingSet64;
        }
        catch { }

        if (extraProcessIds != null)
        {
            foreach (var pid in extraProcessIds)
            {
                pids.Add(pid);
                try
                {
                    using var p = Process.GetProcessById(pid);
                    beforeBytes += p.WorkingSet64;
                }
                catch { }
            }
        }

        // Trigger .NET GC
        GC.Collect(2, GCCollectionMode.Forced, true, true);
        GC.WaitForPendingFinalizers();
        GC.Collect(2, GCCollectionMode.Forced, true, true);

        // Flush working sets
        foreach (var pid in pids)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                if (!p.HasExited)
                {
                    EmptyWorkingSet(p.Handle);
                    // Reset working set min/max
                    SetProcessWorkingSetSize(p.Handle, (IntPtr)(-1), (IntPtr)(-1));
                }
            }
            catch { }
        }

        long afterBytes = 0;
        foreach (var pid in pids)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                if (!p.HasExited)
                {
                    p.Refresh();
                    afterBytes += p.WorkingSet64;
                }
            }
            catch { }
        }

        return (beforeBytes, afterBytes);
    }

    public static void TrimProcess(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            if (!p.HasExited)
            {
                EmptyWorkingSet(p.Handle);
                SetProcessWorkingSetSize(p.Handle, (IntPtr)(-1), (IntPtr)(-1));
            }
        }
        catch { }
    }
}
