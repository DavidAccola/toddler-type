using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ToddlerType;

/// <summary>
/// Low-level mouse hook that blocks right-click, middle-click, and extra mouse buttons.
/// Only left-click is allowed through for cursor positioning.
/// </summary>
public class MouseHook : IDisposable
{
    #region P/Invoke

    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private const int WH_MOUSE_LL = 14;
    
    // Mouse messages
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_MBUTTONDOWN = 0x0207;
    private const int WM_MBUTTONUP = 0x0208;
    private const int WM_XBUTTONDOWN = 0x020B;
    private const int WM_XBUTTONUP = 0x020C;
    private const int WM_MOUSEWHEEL = 0x020A;      // Block scroll wheel too? Optional
    private const int WM_MOUSEHWHEEL = 0x020E;     // Horizontal scroll

    [StructLayout(LayoutKind.Sequential)]
    private struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    #endregion

    private IntPtr _hookHandle = IntPtr.Zero;
    private LowLevelMouseProc? _hookProc;
    private bool _disposed;

    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Set to the main window's HWND after the window is loaded.
    /// Mouse blocking only applies while that window is the foreground window.
    /// </summary>
    public IntPtr MainWindowHandle { get; set; } = IntPtr.Zero;

    private bool IsAppForeground =>
        MainWindowHandle == IntPtr.Zero || GetForegroundWindow() == MainWindowHandle;

    public void Install()
    {
        if (_hookHandle != IntPtr.Zero) return;

        _hookProc = HookCallback;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule!;
        _hookHandle = SetWindowsHookEx(WH_MOUSE_LL, _hookProc, GetModuleHandle(curModule.ModuleName), 0);

        if (_hookHandle == IntPtr.Zero)
        {
            throw new InvalidOperationException($"Failed to install mouse hook. Error: {Marshal.GetLastWin32Error()}");
        }
    }

    public void Uninstall()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && IsEnabled && IsAppForeground)
        {
            int msg = (int)wParam;

            // Block right mouse button
            if (msg == WM_RBUTTONDOWN || msg == WM_RBUTTONUP)
                return (IntPtr)1;

            // Block middle mouse button
            if (msg == WM_MBUTTONDOWN || msg == WM_MBUTTONUP)
                return (IntPtr)1;

            // Block extra mouse buttons (X1, X2 - typically back/forward)
            if (msg == WM_XBUTTONDOWN || msg == WM_XBUTTONUP)
                return (IntPtr)1;

            // Block scroll wheel — prevents it from fighting the smooth scroll animation
            if (msg == WM_MOUSEWHEEL || msg == WM_MOUSEHWHEEL)
                return (IntPtr)1;
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            Uninstall();
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }

    ~MouseHook()
    {
        Dispose();
    }
}
