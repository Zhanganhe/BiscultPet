using System.Diagnostics;
using System.Runtime.InteropServices;
using BiscuitPet.Keyboard;

namespace BiscuitPet.Desktop;

public sealed class GlobalKeyboardHook : IDisposable
{
    private const int WhKeyboardLowLevel = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;

    private readonly KeyboardLayout _keyboardLayout;
    private readonly LowLevelKeyboardProc _procedure;
    private IntPtr _hookHandle;

    public GlobalKeyboardHook(KeyboardLayout keyboardLayout)
    {
        _keyboardLayout = keyboardLayout;
        _procedure = HookCallback;
        var module = Process.GetCurrentProcess().MainModule;
        _hookHandle = SetWindowsHookEx(WhKeyboardLowLevel, _procedure, GetModuleHandle(module?.ModuleName), 0);
        if (_hookHandle == IntPtr.Zero)
        {
            throw new InvalidOperationException("Could not install the global keyboard hook.");
        }
    }

    public event EventHandler<GlobalKeyEventArgs>? KeyDown;

    public event EventHandler<GlobalKeyEventArgs>? KeyUp;

    private IntPtr HookCallback(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0)
        {
            var key = Marshal.PtrToStructure<KeyboardLowLevelData>(data);
            var keyCode = _keyboardLayout.FindByVirtualKey((int)key.VirtualKeyCode)?.Code;
            if (keyCode is not null)
            {
                var args = new GlobalKeyEventArgs(keyCode, (int)key.VirtualKeyCode);
                if (message == (IntPtr)WmKeyDown || message == (IntPtr)WmSysKeyDown)
                {
                    KeyDown?.Invoke(this, args);
                }
                else if (message == (IntPtr)WmKeyUp || message == (IntPtr)WmSysKeyUp)
                {
                    KeyUp?.Invoke(this, args);
                }
            }
        }

        return CallNextHookEx(_hookHandle, code, message, data);
    }

    public void Dispose()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }

    private delegate IntPtr LowLevelKeyboardProc(int code, IntPtr message, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardLowLevelData
    {
        public uint VirtualKeyCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int type, LowLevelKeyboardProc procedure, IntPtr module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hookHandle);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hookHandle, int code, IntPtr message, IntPtr data);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}

public sealed class GlobalKeyEventArgs : EventArgs
{
    public GlobalKeyEventArgs(string code, int virtualKeyCode)
    {
        Code = code;
        VirtualKeyCode = virtualKeyCode;
    }

    public string Code { get; }

    public int VirtualKeyCode { get; }
}
