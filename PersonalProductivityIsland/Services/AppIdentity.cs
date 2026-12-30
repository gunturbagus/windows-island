using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using Windows.Management.Deployment;

namespace PersonalProductivityIsland.Services;

/// <summary>The app that a process belongs to.</summary>
/// <param name="Id">The package family of a Store app, or the path of the EXE.</param>
internal sealed record AppIdentity(string Id, string Name)
{
    private const int LimitedInformation = 0x1000;
    private static readonly Dictionary<string, string> Names = [];

    /// <summary>Null when the process has ended.</summary>
    public static AppIdentity? Of(int processId)
    {
        // WhatsApp, Teams and others run their pages in a shared helper; its parent is the app itself.
        for (var i = 0; i < 4; i++)
        {
            using var process = OpenProcess(LimitedInformation, false, processId);
            if (process.IsInvalid)
                return null;
            if (Read(process, GetPackageFamilyName) is { } family)
                return new(family, NameOf(family, StoreName));
            if (Read(process, (SafeProcessHandle p, ref int size, StringBuilder? text) => QueryFullProcessImageName(p, 0, text ?? new(size), ref size)
                    ? 0 : Marshal.GetLastWin32Error()) is not { } path)
                return null;
            if (Path.GetFileName(path).Equals("msedgewebview2.exe", StringComparison.OrdinalIgnoreCase)
                && NtQueryInformationProcess(process, 0, out var info, Marshal.SizeOf<BasicInformation>(), out _) >= 0)
            {
                processId = (int)info.ParentId;
                continue;
            }
            return new(path, NameOf(path, DesktopName));
        }
        return null;
    }

    private delegate int ReadText(SafeProcessHandle process, ref int size, StringBuilder? text);

    private static string? Read(SafeProcessHandle process, ReadText read)
    {
        var size = 1024;
        var text = new StringBuilder(size);
        return read(process, ref size, text) == 0 ? text.ToString() : null;
    }

    private static string NameOf(string id, Func<string, string> find)
    {
        lock (Names)
            return Names.TryGetValue(id, out var name) ? name : Names[id] = find(id);
    }

    private static string DesktopName(string path)
    {
        var file = Path.GetFileNameWithoutExtension(path);
        if (file.Equals("svchost", StringComparison.OrdinalIgnoreCase))
            return "Windows";
        try
        {
            return FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() is { Length: > 0 } description ? description : file;
        }
        catch (FileNotFoundException)
        {
            return file;
        }
    }

    private static string StoreName(string family)
    {
        try
        {
            if (new PackageManager().FindPackagesForUser("", family).FirstOrDefault()?.DisplayName is { Length: > 0 } name)
                return name;
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException or ArgumentException)
        {
            // Falls back to the technical name.
        }
        return family.Split('_')[0].Split('.')[^1];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BasicInformation
    {
        public IntPtr ExitStatus, Peb, Affinity, Priority, Id, ParentId;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(int access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetPackageFamilyName(SafeProcessHandle process, ref int size, StringBuilder? name);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "QueryFullProcessImageNameW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(SafeProcessHandle process, int flags, StringBuilder path, ref int size);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(SafeProcessHandle process, int kind, out BasicInformation info, int size, out int written);
}
