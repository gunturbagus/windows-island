using System.Runtime.InteropServices;

namespace PersonalProductivityIsland.Services;

/// <summary>Keeps the ids of the processes that receive the camera's picture, as Windows reports them. Never opens the camera.</summary>
internal sealed class CameraActivity : CameraActivity.IReportCallback, IDisposable
{
    private const int MediaFoundation2 = 0x20070;
    private readonly IMonitor? _monitor;
    private readonly bool _started;
    private volatile int[] _processes = [];

    public int[] Processes => _processes;

    public CameraActivity()
    {
        try
        {
            _started = MFStartup(MediaFoundation2, 0) >= 0;
            if (_started && MFCreateSensorActivityMonitor(this, out _monitor) >= 0)
                _monitor?.Start();
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            // Windows N editions come without the media features.
        }
    }

    int IReportCallback.OnActivitiesReport(IReports reports)
    {
        var found = new List<int>();
        if (reports.GetCount(out var cameras) >= 0)
        {
            for (var i = 0; i < cameras; i++)
            {
                if (reports.GetActivityReport(i, out var camera) < 0 || camera is null || camera.GetProcessCount(out var count) < 0)
                    continue;
                for (var p = 0; p < count; p++)
                {
                    if (camera.GetProcessActivity(p, out var process) >= 0 && process is not null
                        && process.GetStreamingState(out var streaming) >= 0 && streaming && process.GetProcessId(out var id) >= 0)
                        found.Add(id);
                }
            }
        }
        _processes = [.. found.Distinct()];
        return 0;
    }

    public void Dispose()
    {
        if (_monitor is not null)
        {
            _monitor.Stop();
            Marshal.ReleaseComObject(_monitor);
        }
        if (_started)
            _ = MFShutdown();
    }

    [DllImport("mfplat.dll")]
    private static extern int MFStartup(int version, int flags);

    [DllImport("mfplat.dll")]
    private static extern int MFShutdown();

    [DllImport("mfsensorgroup.dll")]
    private static extern int MFCreateSensorActivityMonitor(IReportCallback callback, out IMonitor? monitor);

    [ComImport, Guid("D0CEF145-B3F4-4340-A2E5-7A5080CA05CB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMonitor
    {
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
    }

    [ComImport, Guid("DE5072EE-DBE3-46DC-8A87-B6F631194751"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IReportCallback
    {
        [PreserveSig] int OnActivitiesReport(IReports reports);
    }

    [ComImport, Guid("683F7A5E-4A19-43CD-B1A9-DBF4AB3F7777"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IReports
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetActivityReport(int index, out ICamera? report);
    }

    [ComImport, Guid("3E8C4BE1-A8C2-4528-90DE-2851BDE5FEAD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ICamera
    {
        [PreserveSig] int GetFriendlyName(IntPtr text, int size, out int written);
        [PreserveSig] int GetSymbolicLink(IntPtr text, int size, out int written);
        [PreserveSig] int GetProcessCount(out int count);
        [PreserveSig] int GetProcessActivity(int index, out IProcess? process);
    }

    [ComImport, Guid("39DC7F4A-B141-4719-813C-A7F46162A2B8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IProcess
    {
        [PreserveSig] int GetProcessId(out int id);
        [PreserveSig] int GetStreamingState([MarshalAs(UnmanagedType.Bool)] out bool streaming);
    }
}
