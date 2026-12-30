using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PersonalProductivityIsland.Services;

/// <summary>
/// Makes frosted glass from the pixels behind the island. Windows' own blur renders as a solid
/// colour on some PCs, so this reads the small area behind the island, shrinks and blurs it.
/// The pixels stay in memory and are overwritten by the next sample; nothing is stored or sent.
/// </summary>
internal sealed class GlassSampler : IDisposable
{
    private const int Shrink = 8;
    private const int BlurRadius = 2;
    private static readonly TimeSpan IdleInterval = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan BusyInterval = TimeSpan.FromMilliseconds(50);
    private const int BusySamples = 10;

    private readonly Dispatcher _dispatcher;
    private readonly Action<BitmapSource, Int32Rect> _ready;
    private readonly AutoResetEvent _wake = new(false);
    private readonly object _gate = new();
    private Int32Rect _area;
    private bool _paused, _disposed;

    /// <summary>
    /// Returns null if the island cannot be left out of its own sample, which would make it
    /// blur itself. A side effect is that the island does not appear in screenshots.
    /// </summary>
    public static GlassSampler? TryCreate(IntPtr island, Dispatcher dispatcher, Action<BitmapSource, Int32Rect> ready)
    {
        const uint excludeFromCapture = 0x11;
        return SetWindowDisplayAffinity(island, excludeFromCapture) ? new GlassSampler(dispatcher, ready) : null;
    }

    private GlassSampler(Dispatcher dispatcher, Action<BitmapSource, Int32Rect> ready)
    {
        _dispatcher = dispatcher;
        _ready = ready;
        new Thread(Run) { IsBackground = true, Name = "Glass", Priority = ThreadPriority.BelowNormal }.Start();
    }

    /// <summary>Sets the screen area to sample, in physical pixels.</summary>
    public void SetArea(Rect area)
    {
        // Snapped to the sampling grid, so the blur does not shimmer when the area moves.
        int x = (int)Math.Floor(area.Left / Shrink) * Shrink, y = (int)Math.Floor(area.Top / Shrink) * Shrink;
        var next = new Int32Rect(x, y,
            Math.Max(1, (int)Math.Ceiling((area.Right - x) / Shrink)) * Shrink,
            Math.Max(1, (int)Math.Ceiling((area.Bottom - y) / Shrink)) * Shrink);
        lock (_gate)
        {
            if (next == _area)
                return;
            _area = next;
        }
        _wake.Set();
    }

    public void SetPaused(bool paused)
    {
        lock (_gate) _paused = paused;
        if (!paused) _wake.Set();
    }

    public void Dispose()
    {
        lock (_gate) _disposed = true;
        _wake.Set();
    }

    private void Run()
    {
        byte[] previous = [];
        var previousArea = Int32Rect.Empty;
        var busy = 0;
        while (true)
        {
            Int32Rect area;
            bool paused;
            lock (_gate)
            {
                if (_disposed) return;
                (area, paused) = (_area, _paused);
            }
            if (paused || area.IsEmpty)
            {
                _wake.WaitOne();
                continue;
            }

            int w = area.Width / Shrink, h = area.Height / Shrink;
            var pixels = Capture(area, w, h);
            if (pixels is not null && (area != previousArea || !pixels.AsSpan().SequenceEqual(previous)))
            {
                (previous, previousArea) = (pixels, area);
                busy = BusySamples;
                var image = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, Frost(pixels, w, h), w * 4);
                image.Freeze();
                _dispatcher.BeginInvoke(DispatcherPriority.Render, () => _ready(image, area));
            }
            else if (busy > 0)
            {
                busy--;
            }
            _wake.WaitOne(busy > 0 ? BusyInterval : IdleInterval);
        }
    }

    private static byte[]? Capture(Int32Rect area, int w, int h)
    {
        const uint copy = 0x00CC0020;
        const int averagePixels = 4;
        var screen = GetDC(IntPtr.Zero);
        var memory = CreateCompatibleDC(screen);
        var header = new BitmapHeader { Size = Marshal.SizeOf<BitmapHeader>(), Width = w, Height = -h, Planes = 1, Bits = 32 };
        var bitmap = CreateDIBSection(memory, ref header, 0, out var bits, IntPtr.Zero, 0);
        try
        {
            if (bitmap == IntPtr.Zero)
                return null;
            var old = SelectObject(memory, bitmap);
            SetStretchBltMode(memory, averagePixels);
            var copied = StretchBlt(memory, 0, 0, w, h, screen, area.X, area.Y, area.Width, area.Height, copy);
            GdiFlush();
            var pixels = new byte[w * h * 4];
            if (copied) Marshal.Copy(bits, pixels, 0, pixels.Length);
            SelectObject(memory, old);
            return copied ? pixels : null;
        }
        finally
        {
            DeleteObject(bitmap);
            DeleteDC(memory);
            _ = ReleaseDC(IntPtr.Zero, screen);
        }
    }

    internal static byte[] Frost(byte[] source, int w, int h)
    {
        var a = (byte[])source.Clone();
        var b = new byte[a.Length];
        for (var pass = 0; pass < 2; pass++)
        {
            Blur(a, b, w, h, 4, w * 4);
            Blur(b, a, h, w, w * 4, 4);
        }

        for (var i = 0; i < a.Length; i += 4)
        {
            double blue = a[i], green = a[i + 1], red = a[i + 2];
            var light = 0.11 * blue + 0.59 * green + 0.30 * red;
            // Richer colour, and bright areas dimmed so white text stays readable on them.
            var dim = 1 - 0.62 * light / 255;
            a[i] = Tone(blue);
            a[i + 1] = Tone(green);
            a[i + 2] = Tone(red);
            byte Tone(double c) => (byte)Math.Clamp((light + (c - light) * 1.35) * dim, 0, 255);
        }
        return a;
    }

    /// <summary>Averages neighbours along one direction, repeating the pixels at the edges.</summary>
    private static void Blur(byte[] from, byte[] to, int length, int lines, int step, int lineStep)
    {
        for (var line = 0; line < lines; line++)
            for (var i = 0; i < length; i++)
                for (var channel = 0; channel < 3; channel++)
                {
                    var sum = 0;
                    for (var k = -BlurRadius; k <= BlurRadius; k++)
                        sum += from[line * lineStep + Math.Clamp(i + k, 0, length - 1) * step + channel];
                    to[line * lineStep + i * step + channel] = (byte)(sum / (2 * BlurRadius + 1));
                }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public int Size, Width, Height;
        public short Planes, Bits;
        public int Compression, ImageSize, XPerMeter, YPerMeter, Used, Important;
    }

    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader header, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr item);
    [DllImport("gdi32.dll")] private static extern int SetStretchBltMode(IntPtr dc, int mode);
    [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GdiFlush();
    [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteObject(IntPtr item);
    [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool StretchBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int sx, int sy, int sw, int sh, uint operation);
}
