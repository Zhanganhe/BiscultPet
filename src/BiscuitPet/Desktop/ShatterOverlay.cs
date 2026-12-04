using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace BiscuitPet.Desktop;

public sealed class ShatterOverlay : Form
{
    private const int WsExLayered = 0x00080000;
    private const int WsExNoActivate = 0x08000000;
    private const int WsExTransparent = 0x00000020;
    private const int UlwAlpha = 2;
    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(1450);
    private readonly ShatterTheme _theme;
    private readonly Point _center;
    private readonly Stopwatch _stopwatch = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 };
    private readonly Bitmap _biter;
    private readonly Bitmap _backdrop;
    private Bitmap? _surface;
    private IntPtr _memoryDc;
    private IntPtr _windowBitmap;
    private IntPtr _windowBits;
    private byte[] _pixelBuffer = [];
    private float _opacity = 1f;

    public ShatterOverlay(ShatterTheme theme, Point screenCenter)
    {
        _theme = theme;
        var biterPath = Path.Combine(AppContext.BaseDirectory, "assets", "shatter-cat-fierce.png");
        using var biterSource = Image.FromFile(biterPath);
        _biter = new Bitmap(biterSource);
        var screen = Screen.FromPoint(screenCenter);
        var side = (int)MathF.Round(Math.Clamp(MathF.Min(screen.Bounds.Width, screen.Bounds.Height) * 0.48f, 320f, 560f));
        var left = Math.Clamp(screenCenter.X - side / 2, screen.Bounds.Left, screen.Bounds.Right - side);
        var top = Math.Clamp(screenCenter.Y - side / 2, screen.Bounds.Top, screen.Bounds.Bottom - side);
        Bounds = new Rectangle(left, top, side, side);
        _center = new Point(screenCenter.X - left, screenCenter.Y - top);
        using var capture = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(capture))
        {
            graphics.CopyFromScreen(Left, Top, 0, 0, capture.Size, CopyPixelOperation.SourceCopy);
        }

        _backdrop = ShatterVisuals.CreateBlurredBackdrop(capture);

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        _timer.Tick += (_, _) => OnTick();
        Shown += (_, _) =>
        {
            _stopwatch.Start();
            Render();
            _timer.Start();
        };
        FormClosed += (_, _) => _timer.Stop();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= WsExLayered | WsExNoActivate | WsExTransparent;
            return parameters;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
    }

    private void OnTick()
    {
        var progress = Math.Clamp((float)(_stopwatch.Elapsed / Duration), 0f, 1f);
        _opacity = 1f - SmoothStep(0.78f, 1f, progress);
        Render();
        if (progress >= 1f)
        {
            Close();
        }
    }

    private void Render()
    {
        if (!IsHandleCreated)
        {
            return;
        }

        _surface ??= new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(_surface);
        graphics.Clear(Color.Transparent);
        var progress = _stopwatch.IsRunning
            ? Math.Clamp((float)(_stopwatch.Elapsed / Duration), 0f, 1f)
            : 0f;
        ShatterVisuals.Render(graphics, ClientSize, _center, progress, _theme, _biter, _backdrop);
        Present();
    }

    private void Present()
    {
        var surface = _surface ?? throw new InvalidOperationException("The shatter surface has not been initialized.");
        EnsureLayeredSurface();
        CopySurfaceToDib(surface);

        var position = new NativePoint(Left, Top);
        var size = new NativeSize(Width, Height);
        var source = new NativePoint(0, 0);
        var blend = new BlendFunction
        {
            BlendOp = 0,
            SourceConstantAlpha = (byte)MathF.Round(_opacity * 255f),
            AlphaFormat = 1
        };

        using var target = CreateGraphics();
        var targetDc = target.GetHdc();
        try
        {
            if (!UpdateLayeredWindow(Handle, targetDc, ref position, ref size, _memoryDc, ref source, 0, ref blend, UlwAlpha))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }
        finally
        {
            target.ReleaseHdc(targetDc);
        }
    }

    private void EnsureLayeredSurface()
    {
        if (_memoryDc != IntPtr.Zero)
        {
            return;
        }

        _pixelBuffer = new byte[Width * Height * 4];
        var info = new BitmapInfoHeader
        {
            Size = 40,
            Width = Width,
            Height = -Height,
            Planes = 1,
            BitCount = 32,
            Compression = 0
        };
        _windowBitmap = CreateDIBSection(IntPtr.Zero, ref info, 0, out _windowBits, IntPtr.Zero, 0);
        if (_windowBitmap == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        _memoryDc = CreateCompatibleDC(IntPtr.Zero);
        if (_memoryDc == IntPtr.Zero || SelectObject(_memoryDc, _windowBitmap) == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    private void CopySurfaceToDib(Bitmap surface)
    {
        var data = surface.LockBits(
            new Rectangle(0, 0, surface.Width, surface.Height),
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppArgb);
        try
        {
            Marshal.Copy(data.Scan0, _pixelBuffer, 0, _pixelBuffer.Length);
        }
        finally
        {
            surface.UnlockBits(data);
        }

        for (var index = 0; index < _pixelBuffer.Length; index += 4)
        {
            var alpha = _pixelBuffer[index + 3];
            _pixelBuffer[index] = (byte)(_pixelBuffer[index] * alpha / 255);
            _pixelBuffer[index + 1] = (byte)(_pixelBuffer[index + 1] * alpha / 255);
            _pixelBuffer[index + 2] = (byte)(_pixelBuffer[index + 2] * alpha / 255);
        }

        Marshal.Copy(_pixelBuffer, 0, _windowBits, _pixelBuffer.Length);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Stop();
            _timer.Dispose();
            _biter.Dispose();
            _backdrop.Dispose();
            _surface?.Dispose();
            if (_memoryDc != IntPtr.Zero)
            {
                DeleteDC(_memoryDc);
            }

            if (_windowBitmap != IntPtr.Zero)
            {
                DeleteObject(_windowBitmap);
            }
        }

        base.Dispose(disposing);
    }

    private static float SmoothStep(float start, float end, float value)
    {
        var amount = Math.Clamp((value - start) / (end - start), 0f, 1f);
        return amount * amount * (3f - 2f * amount);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public NativePoint(int x, int y)
        {
            X = x;
            Y = y;
        }

        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize
    {
        public NativeSize(int width, int height)
        {
            Width = width;
            Height = height;
        }

        public int Width;
        public int Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(
        IntPtr window,
        IntPtr destination,
        ref NativePoint position,
        ref NativeSize size,
        IntPtr source,
        ref NativePoint sourcePosition,
        int colorKey,
        ref BlendFunction blend,
        uint flags);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateDIBSection(
        IntPtr dc,
        ref BitmapInfoHeader info,
        uint usage,
        out IntPtr bits,
        IntPtr section,
        uint offset);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr dc, IntPtr handle);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr dc);
}
