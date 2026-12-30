using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PersonalProductivityIsland.Services;

/// <summary>The picture Explorer shows for a file or folder: a thumbnail, or else its icon.</summary>
internal static class FileThumbnail
{
    private const int Pending = unchecked((int)0x8000000A); // Windows is still making the picture
    private const int Attempts = 15;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(200);

    /// <summary>Can be slow for large or online files, so call it away from the UI thread. Null when there is no picture.</summary>
    public static BitmapSource? Load(string path, int size)
    {
        IShellItemImageFactory? factory = null;
        var bitmap = IntPtr.Zero;
        try
        {
            var iid = typeof(IShellItemImageFactory).GUID;
            if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out factory) < 0 || factory is null)
                return null;
            var result = Pending;
            for (var attempt = 0; attempt < Attempts && result == Pending; attempt++)
            {
                if (attempt > 0)
                    Thread.Sleep(RetryDelay);
                result = factory.GetImage(new NativeSize { Width = size, Height = size }, 0, out bitmap);
            }
            return result < 0 ? null : Copy(bitmap);
        }
        finally
        {
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            if (factory is not null) Marshal.ReleaseComObject(factory);
        }
    }

    /// <summary>Copied by hand because WPF's own conversion drops the transparency of icons.</summary>
    private static BitmapSource? Copy(IntPtr bitmap)
    {
        if (GetObject(bitmap, Marshal.SizeOf<NativeBitmap>(), out var info) == 0)
            return null;
        var header = new BitmapHeader
        {
            Size = Marshal.SizeOf<BitmapHeader>(), Width = info.Width, Height = -info.Height, Planes = 1, BitCount = 32 // Negative: top row first
        };
        var pixels = new byte[info.Width * info.Height * 4];
        var screen = GetDC(IntPtr.Zero);
        var rows = GetDIBits(screen, bitmap, 0, (uint)info.Height, pixels, ref header, 0);
        _ = ReleaseDC(IntPtr.Zero, screen);
        if (rows == 0)
            return null;

        var hasAlpha = false;
        for (var i = 3; i < pixels.Length && !hasAlpha; i += 4)
            hasAlpha = pixels[i] != 0;
        var image = BitmapSource.Create(info.Width, info.Height, 96, 96, hasAlpha ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, pixels, info.Width * 4);
        image.Freeze();
        return image;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize { public int Width, Height; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeBitmap { public int Type, Width, Height, WidthBytes; public ushort Planes, BitsPixel; public IntPtr Bits; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public int Size, Width, Height;
        public ushort Planes, BitCount;
        public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ColorsUsed, ColorsImportant;
    }

    [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(NativeSize size, int flags, out IntPtr bitmap);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid iid, out IShellItemImageFactory? item);

    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] private static extern int GetObject(IntPtr handle, int size, out NativeBitmap bitmap);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr dc, IntPtr bitmap, uint start, uint lines, [Out] byte[] bits, ref BitmapHeader info, uint usage);
    [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteObject(IntPtr handle);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
}
