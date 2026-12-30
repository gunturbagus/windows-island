using System.Runtime.InteropServices;

namespace PersonalProductivityIsland.Services;

/// <summary>The parts of the Windows Core Audio API that the island uses.</summary>
internal static class CoreAudio
{
    private const int Render = 0, Multimedia = 1, AllContexts = 0x17;

    /// <summary>The default speakers or headphones, or null without an audio device. The caller releases it.</summary>
    public static IMMDevice? DefaultSpeakers()
    {
        object? enumerator = null;
        try
        {
            enumerator = new MMDeviceEnumerator();
            return ((IMMDeviceEnumerator)enumerator).GetDefaultAudioEndpoint(Render, Multimedia, out var device) >= 0 ? device : null;
        }
        catch (COMException)
        {
            return null;
        }
        finally
        {
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
    }

    /// <summary>For following device changes. Null when the audio service is not available. The caller releases it.</summary>
    public static IMMDeviceEnumerator? CreateEnumerator()
    {
        try
        {
            return (IMMDeviceEnumerator)new MMDeviceEnumerator();
        }
        catch (COMException)
        {
            return null;
        }
    }

    public static T? Activate<T>(IMMDevice device) where T : class
    {
        var iid = typeof(T).GUID;
        return device.Activate(ref iid, AllContexts, IntPtr.Zero, out var instance) >= 0 ? (T)instance : null;
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice? device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice? device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient client);
    }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMNotificationClient
    {
        [PreserveSig] int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int state);
        [PreserveSig] int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string? id);
        [PreserveSig] int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropertyKey key);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PropertyKey(string format, int id)
    {
        public Guid Format = new(format);
        public int Id = id;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropertyValue value);
    }

    /// <summary>PROPVARIANT, limited to the two kinds of value that are read here.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct PropertyValue
    {
        private const short Number = 19, Text = 31;
        [FieldOffset(0)] private readonly short _type;
        [FieldOffset(8)] private readonly int _number;
        [FieldOffset(8)] private readonly IntPtr _text;

        public readonly int? AsNumber() => _type == Number ? _number : null;
        public readonly string? AsText() => _type == Text ? Marshal.PtrToStringUni(_text) : null;
    }

    [DllImport("ole32.dll")]
    internal static extern int PropVariantClear(ref PropertyValue value);

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore? store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioMeterInformation
    {
        [PreserveSig] int GetPeakValue(out float peak);
    }

    // Declared up to the last method used; the order is the native one.
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
        [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float decibels, ref Guid context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        [PreserveSig] int GetMasterVolumeLevel(out float decibels);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float decibels, ref Guid context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float decibels);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }

    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolumeCallback
    {
        [PreserveSig] int OnNotify(IntPtr data);
    }

    /// <summary>Start of AUDIO_VOLUME_NOTIFICATION_DATA.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct VolumeNotification
    {
        public Guid Context;
        [MarshalAs(UnmanagedType.Bool)] public bool Muted;
        public float Level;
    }
}
