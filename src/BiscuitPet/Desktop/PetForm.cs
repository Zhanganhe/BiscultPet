using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using BiscuitPet.Keyboard;
using BiscuitPet.Rendering;
using BiscuitPet.State;

namespace BiscuitPet.Desktop;

public sealed class PetForm : Form
{
    private const int WsExLayered = 0x00080000;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const int UlwAlpha = 2;

    private readonly AnimationLibrary _animationLibrary;
    private readonly AnimationPlayer _animationPlayer;
    private readonly StateController _stateController;
    private readonly StateTransition _transition = new();
    private readonly EdgeFade _edgeFade = new();
    private readonly StartupRegistration _startupRegistration = new();
    private readonly CatContextMenu _contextMenu = new();
    private readonly ToolStripMenuItem _startupItem;
    private readonly ToolStripMenuItem _shatterItem;
    private readonly DoubleClickShatterTrigger _doubleClickShatterTrigger = new(3, TimeSpan.FromSeconds(2));
    private readonly DragDizzyTrigger _dragDizzyTrigger = new(3, TimeSpan.FromMilliseconds(1200), 18);
    private readonly HashSet<string> _pressedKeyCodes = new(StringComparer.Ordinal);
    private readonly KeyboardLayout _keyboardLayout = new();
    private readonly GlobalKeyboardHook _keyboardHook;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 };
    private readonly Stopwatch _stopwatch = new();
    private readonly ToolStripMenuItem _autoBehaviorItem;
    private Bitmap? _surface;
    private IntPtr _memoryDc;
    private IntPtr _windowBitmap;
    private IntPtr _windowBits;
    private byte[] _pixelBuffer = [];
    private TimeSpan _lastTick;
    private TimeSpan _stateElapsed;
    private TimeSpan _stateDuration = TimeSpan.FromSeconds(5);
    private TimeSpan _activeKeyRemaining;
    private string? _activeKeyCode;
    private bool _autoBehavior = true;
    private bool _dragging;
    private bool _mouseMoved;
    private ShatterOverlay? _shatterOverlay;
    private bool _shatterActive;
    private bool _closing;
    private Point _dragOffset;
    private Point _mouseDownPoint;
    private TimeSpan _runMotionElapsed;
    private TimeSpan _nextJumpIn = TimeSpan.FromSeconds(3);
    private TimeSpan? _jumpElapsed;
    private int? _wrapPosition;

    public PetForm()
    {
        var animationRoot = Path.Combine(AppContext.BaseDirectory, "assets", "animations");
        _animationLibrary = new AnimationLibrary(animationRoot);
        _stateController = new StateController();
        _stateDuration = GetStateDuration(_stateController.CurrentState);
        _animationPlayer = new AnimationPlayer(
            _animationLibrary.GetFrameCount,
            _animationLibrary.GetTiming,
            _stateController.CurrentState);
        _edgeFade.FadedOut += ApplyWrappedPosition;
        _transition.StateChanged += state => ApplyState(state, manual: false);
        _keyboardHook = new GlobalKeyboardHook(_keyboardLayout);
        _keyboardHook.KeyDown += OnGlobalKeyDown;
        _keyboardHook.KeyUp += OnGlobalKeyUp;

        Text = "BiscuitPet";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(420, 420);
        AutoScaleMode = AutoScaleMode.Dpi;
        Cursor = Cursors.Hand;

        var workingArea = (Screen.PrimaryScreen ?? throw new InvalidOperationException("No primary screen found.")).WorkingArea;
        Location = new Point(workingArea.Right - Width - 36, workingArea.Bottom - Height - 36);

        _autoBehaviorItem = new CatContextMenu.CompactMenuItem("自动行为") { Checked = true };
        _autoBehaviorItem.Click += (_, _) =>
        {
            _autoBehavior = !_autoBehavior;
            _autoBehaviorItem.Checked = _autoBehavior;
            _stateElapsed = TimeSpan.Zero;
        };

        _startupItem = new CatContextMenu.CompactMenuItem("开机自启动")
        {
            CheckOnClick = true,
            Checked = _startupRegistration.IsEnabled()
        };
        _startupItem.Click += OnStartupItemClick;

        _shatterItem = new CatContextMenu.CompactMenuItem("碎屏");
        _shatterItem.Click += (_, _) => ShowShatter(new Point(Left + Width / 2, Top + Height / 2));

        _contextMenu.Items.Add(_autoBehaviorItem);
        _contextMenu.Items.Add(_startupItem);
        _contextMenu.Items.Add(new CatContextMenu.CompactSeparator());
        foreach (var (state, label) in new[]
                 {
                     (PetState.Sleep, "睡觉打呼噜"),
                     (PetState.Groom, "舔爪子"),
                     (PetState.Eat, "吃猫粮"),
                     (PetState.Run, "桌面跑动"),
                     (PetState.Yarn, "原地玩毛线团"),
                     (PetState.YarnChase, "追毛线团")
                 })
        {
            var item = new CatContextMenu.CompactMenuItem(label);
            item.Click += (_, _) => SelectState(state, manual: true);
            _contextMenu.Items.Add(item);
        }

        _contextMenu.Items.Add(new CatContextMenu.CompactSeparator());
        _contextMenu.Items.Add(_shatterItem);
        _contextMenu.Items.Add(new CatContextMenu.CompactSeparator());
        var exitItem = new CatContextMenu.CompactMenuItem("退出");
        exitItem.Click += (_, _) => Close();
        _contextMenu.Items.Add(exitItem);

        MouseDown += OnMouseDown;
        MouseDoubleClick += OnMouseDoubleClick;
        MouseMove += OnMouseMove;
        MouseUp += OnMouseUp;
        _timer.Tick += (_, _) => OnTick();
        Shown += (_, _) =>
        {
            _stopwatch.Start();
            _lastTick = _stopwatch.Elapsed;
            _timer.Start();
            Render();
        };
        FormClosed += (_, _) =>
        {
            _closing = true;
            _timer.Stop();
        };
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= WsExLayered | WsExToolWindow | WsExNoActivate;
            return parameters;
        }
    }

    private void OnGlobalKeyDown(object? sender, GlobalKeyEventArgs e)
    {
        if (!_pressedKeyCodes.Add(e.Code))
        {
            return;
        }

        _transition.Cancel();
        _stateElapsed = TimeSpan.Zero;
        _stateController.NotifyKeyDown(e.Code);
        _activeKeyCode = e.Code;
        _activeKeyRemaining = TimeSpan.FromMilliseconds(260);
    }

    private void OnGlobalKeyUp(object? sender, GlobalKeyEventArgs e)
    {
        _pressedKeyCodes.Remove(e.Code);
        _stateController.NotifyKeyUp(e.Code);
    }

    private void OnTick()
    {
        var now = _stopwatch.Elapsed;
        var elapsed = now - _lastTick;
        _lastTick = now;
        if (elapsed <= TimeSpan.Zero)
        {
            return;
        }

        _stateController.Update(elapsed);
        if (_stateController.CurrentState != _animationPlayer.State)
        {
            _animationPlayer.SetState(_stateController.CurrentState);
            _stateElapsed = TimeSpan.Zero;
            _stateDuration = GetStateDuration(_stateController.CurrentState);
            if (_stateController.CurrentState is PetState.Run or PetState.YarnChase)
            {
                ResetRunMotion();
            }
        }

        if (_autoBehavior
            && _stateController.CurrentState is not PetState.Typing and not PetState.Startle and not PetState.Dizzy
            && !_transition.IsTransitioning)
        {
            _stateElapsed += elapsed;
            if (_stateElapsed >= _stateDuration)
            {
                _transition.Begin(_stateController.PickNextState());
            }
        }

        _activeKeyRemaining -= elapsed;
        _animationPlayer.Update(elapsed);
        _transition.Update(elapsed);
        if (_stateController.CurrentState is PetState.Run or PetState.YarnChase && !_dragging)
        {
            UpdateRunMotion(elapsed);
            MoveAcrossDesktop(elapsed);
        }

        Render();
    }

    private void OnStartupItemClick(object? sender, EventArgs e)
    {
        try
        {
            _startupRegistration.SetEnabled(_startupItem.Checked);
        }
        catch
        {
            _startupItem.Checked = _startupRegistration.IsEnabled();
            MessageBox.Show(
                this,
                "暂时无法更改开机自启动设置，请稍后再试。",
                "BiscuitPet",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
    }

    private void OnMouseDoubleClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left
            || !_doubleClickShatterTrigger.RegisterDoubleClick(_stopwatch.Elapsed))
        {
            return;
        }

        ShowShatter(PointToScreen(e.Location));
    }

    private void ShowShatter(Point screenCenter)
    {
        if (_shatterOverlay is not null)
        {
            return;
        }

        _shatterActive = true;
        Hide();
        ShatterOverlay overlay;
        try
        {
            overlay = new ShatterOverlay(ShatterTheme.Blue, screenCenter);
        }
        catch
        {
            _shatterActive = false;
            Show();
            Render();
            throw;
        }

        _shatterOverlay = overlay;
        overlay.FormClosed += (_, _) =>
        {
            if (!ReferenceEquals(_shatterOverlay, overlay))
            {
                return;
            }

            _shatterOverlay = null;
            _shatterActive = false;
            overlay.Dispose();
            if (!_closing && !IsDisposed)
            {
                Show();
                Render();
            }
        };
        overlay.Show();
    }

    private void SelectState(PetState state, bool manual)
    {
        _transition.Cancel();
        _edgeFade.Cancel();
        _wrapPosition = null;
        ApplyState(state, manual);
    }

    private void ApplyState(PetState state, bool manual)
    {
        _edgeFade.Cancel();
        _wrapPosition = null;
        _stateController.SelectState(state);
        _animationPlayer.SetState(state);
        _stateElapsed = TimeSpan.Zero;
        _stateDuration = GetStateDuration(state);
        if (state is PetState.Run or PetState.YarnChase)
        {
            ResetRunMotion();
        }
        if (manual)
        {
            _autoBehavior = false;
            _autoBehaviorItem.Checked = false;
        }
    }

    private static TimeSpan GetStateDuration(PetState state)
    {
        var seconds = state switch
        {
            PetState.Sleep => Random.Shared.Next(30, 61),
            PetState.Groom => Random.Shared.Next(25, 46),
            PetState.Eat => Random.Shared.Next(25, 46),
            PetState.Dizzy => 4,
            PetState.Startle => 1.8,
            PetState.Run => Random.Shared.Next(20, 41),
            PetState.Yarn => Random.Shared.Next(20, 41),
            PetState.YarnChase => Random.Shared.Next(20, 41),
            _ => 4
        };
        return TimeSpan.FromSeconds(seconds);
    }

    private void ResetRunMotion()
    {
        _runMotionElapsed = TimeSpan.Zero;
        _jumpElapsed = null;
        _nextJumpIn = TimeSpan.FromSeconds(Random.Shared.NextDouble() * 2 + 2.5);
    }

    private void UpdateRunMotion(TimeSpan elapsed)
    {
        _runMotionElapsed += elapsed;
        if (_jumpElapsed is null)
        {
            _nextJumpIn -= elapsed;
            if (_nextJumpIn <= TimeSpan.Zero)
            {
                _jumpElapsed = TimeSpan.Zero;
            }

            return;
        }

        _jumpElapsed += elapsed;
        if (_jumpElapsed >= TimeSpan.FromMilliseconds(550))
        {
            _jumpElapsed = null;
            _nextJumpIn = TimeSpan.FromSeconds(Random.Shared.NextDouble() * 3 + 3);
        }
    }

    private float GetRunVerticalOffset()
    {
        var bob = MathF.Sin((float)(_runMotionElapsed.TotalSeconds * Math.PI * 3)) * 3f;
        if (_jumpElapsed is null)
        {
            return bob;
        }

        var progress = (float)(_jumpElapsed.Value.TotalSeconds / 0.55);
        return bob - MathF.Sin(progress * MathF.PI) * 42f;
    }

    private void MoveAcrossDesktop(TimeSpan elapsed)
    {
        var workingArea = Screen.FromControl(this).WorkingArea;
        var direction = _stateController.CurrentState == PetState.YarnChase
            ? MovementDirection.Right
            : MovementDirection.Left;
        _edgeFade.Update(elapsed);
        var result = DesktopMovement.GetNextX(
            Left,
            elapsed,
            workingArea,
            Width,
            direction,
            GetVisibleWidth());

        if (_wrapPosition.HasValue)
        {
            return;
        }

        if (result.Wrapped && !_edgeFade.IsActive)
        {
            _wrapPosition = result.X;
            _edgeFade.Begin();
            return;
        }

        Left = result.X;
    }

    private int GetVisibleWidth()
    {
        var frame = _animationLibrary.GetFrames(_animationPlayer.State)[_animationPlayer.FrameIndex];
        var scale = RenderScale.GetScale(_animationPlayer.State, frame.Size, Size);
        return (int)MathF.Round(frame.Width * scale);
    }

    private void ApplyWrappedPosition()
    {
        if (_wrapPosition is { } position)
        {
            Left = position;
            _wrapPosition = null;
        }
    }

    private void Render()
    {
        if (Handle == IntPtr.Zero)
        {
            return;
        }

        _surface ??= new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(_surface);
        graphics.Clear(Color.Transparent);
        graphics.CompositingMode = CompositingMode.SourceOver;
        graphics.CompositingQuality = CompositingQuality.HighQuality;
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var frame = _animationLibrary.GetFrames(_animationPlayer.State)[_animationPlayer.FrameIndex];
        var scale = RenderScale.GetScale(_animationPlayer.State, frame.Size, Size);
        var width = frame.Width * scale;
        var height = frame.Height * scale;
        var startleOffset = _animationPlayer.State == PetState.Startle
            ? StartleMotion.GetOffset(_animationPlayer.FrameIndex, _animationLibrary.GetFrameCount(_animationPlayer.State))
            : PointF.Empty;
        var x = (Width - width) / 2f + startleOffset.X;
        var runOffset = _animationPlayer.State is PetState.Run or PetState.YarnChase
            ? GetRunVerticalOffset()
            : 0f;
        var y = Height - height - 34f + runOffset + startleOffset.Y;

        var saved = graphics.Save();
        graphics.TranslateTransform(x + width / 2f, y + height / 2f);
        graphics.DrawImage(frame, -width / 2f, -height / 2f, width, height);
        graphics.Restore(saved);

        if (_animationPlayer.State == PetState.Typing && _activeKeyRemaining > TimeSpan.Zero && _activeKeyCode is not null)
        {
            DrawKeyHighlight(graphics, x, y, width, height, _activeKeyCode);
        }

        Present();
    }

    private void Present()
    {
        var surface = _surface ?? throw new InvalidOperationException("The pet surface has not been initialized.");
        EnsureLayeredSurface();
        CopySurfaceToDib(surface);

        var position = new NativePoint(Left, Top);
        var size = new NativeSize(Width, Height);
        var source = new NativePoint(0, 0);
        var blend = new BlendFunction
        {
            BlendOp = 0,
            SourceConstantAlpha = (byte)MathF.Round(
                (_shatterActive ? 0f : 1f) * _transition.Opacity * _edgeFade.Opacity / 255f),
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

    private void DrawKeyHighlight(Graphics graphics, float x, float y, float width, float height, string code)
    {
        var key = _keyboardLayout.FindByCode(code);
        if (key is null)
        {
            return;
        }

        var keyboardX = x + width * 0.03f;
        var keyboardY = y + height * 0.62f;
        var keyboardWidth = width * 0.58f;
        var keyboardHeight = height * 0.33f;
        var keyCenterX = keyboardX + (key.X + key.Width / 2f) * keyboardWidth;
        var keyCenterY = keyboardY + (key.Y + key.Height / 2f) * keyboardHeight;
        var angle = -12f * MathF.PI / 180f;
        var centerX = keyboardX + keyboardWidth / 2f;
        var centerY = keyboardY + keyboardHeight / 2f;
        var dx = keyCenterX - centerX;
        var dy = (keyCenterY - centerY) * 0.72f;
        var rotatedX = centerX + dx * MathF.Cos(angle) - dy * MathF.Sin(angle);
        var rotatedY = centerY + dx * MathF.Sin(angle) + dy * MathF.Cos(angle);

        var saved = graphics.Save();
        graphics.TranslateTransform(rotatedX, rotatedY);
        graphics.RotateTransform(-12);
        using var brush = new SolidBrush(Color.FromArgb(125, 117, 170, 196));
        graphics.FillEllipse(brush, -9, -5, 18, 10);
        graphics.Restore(saved);
    }

    private void OnMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _dragging = true;
            _edgeFade.Cancel();
            _wrapPosition = null;
            _mouseMoved = false;
            _dragDizzyTrigger.Reset();
            _dragOffset = e.Location;
            _mouseDownPoint = e.Location;
            Capture = true;
        }
        else if (e.Button == MouseButtons.Right)
        {
            _contextMenu.Show(this, e.Location);
        }
    }

    private void OnMouseMove(object? sender, MouseEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        if (Math.Abs(e.X - _mouseDownPoint.X) > 4 || Math.Abs(e.Y - _mouseDownPoint.Y) > 4)
        {
            _mouseMoved = true;
        }

        var deltaX = e.X - _dragOffset.X;
        var deltaY = e.Y - _dragOffset.Y;
        Left += deltaX;
        Top += deltaY;

        if (_dragDizzyTrigger.RegisterMovement(_stopwatch.Elapsed, deltaX))
        {
            _transition.Cancel();
            _stateElapsed = TimeSpan.Zero;
            _stateController.NotifyDragDizzy();
        }
    }

    private void OnMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        _dragging = false;
        _dragDizzyTrigger.Reset();
        Capture = false;
        if (!_mouseMoved)
        {
            _transition.Cancel();
            _stateElapsed = TimeSpan.Zero;
            _stateController.NotifyClick();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Stop();
            _timer.Dispose();
            _edgeFade.FadedOut -= ApplyWrappedPosition;
            _keyboardHook.KeyDown -= OnGlobalKeyDown;
            _keyboardHook.KeyUp -= OnGlobalKeyUp;
            _keyboardHook.Dispose();
            _animationLibrary.Dispose();
            _surface?.Dispose();
            if (_memoryDc != IntPtr.Zero)
            {
                DeleteDC(_memoryDc);
            }

            if (_windowBitmap != IntPtr.Zero)
            {
                DeleteObject(_windowBitmap);
            }

            _contextMenu.Dispose();
            var shatterOverlay = _shatterOverlay;
            _shatterOverlay = null;
            _shatterActive = false;
            shatterOverlay?.Dispose();
        }

        base.Dispose(disposing);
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
