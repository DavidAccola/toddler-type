using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ToddlerType;

/// <summary>
/// Low-level keyboard hook that blocks system keys (Win, Alt+Tab, Alt+F4, etc.)
/// but allows normal typing keys through.
/// </summary>
public class KeyboardHook : IDisposable
{
    #region P/Invoke

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

    private const uint GA_ROOT = 2;

    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    // Virtual key codes
    private const int VK_BACK = 0x08;      // Backspace
    private const int VK_TAB = 0x09;
    private const int VK_RETURN = 0x0D;    // Enter
    private const int VK_SHIFT = 0x10;
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12;      // Alt
    private const int VK_PAUSE = 0x13;
    private const int VK_CAPITAL = 0x14;   // Caps Lock
    private const int VK_ESCAPE = 0x1B;
    private const int VK_SPACE = 0x20;
    private const int VK_PRIOR = 0x21;     // Page Up
    private const int VK_NEXT = 0x22;      // Page Down
    private const int VK_END = 0x23;
    private const int VK_HOME = 0x24;
    private const int VK_LEFT = 0x25;
    private const int VK_UP = 0x26;
    private const int VK_RIGHT = 0x27;
    private const int VK_DOWN = 0x28;
    private const int VK_SNAPSHOT = 0x2C;  // Print Screen
    private const int VK_INSERT = 0x2D;
    private const int VK_DELETE = 0x2E;
    private const int VK_LWIN = 0x5B;
    private const int VK_RWIN = 0x5C;
    private const int VK_APPS = 0x5D;      // Context menu key
    private const int VK_F1 = 0x70;
    private const int VK_F2 = 0x71;
    private const int VK_F3 = 0x72;
    private const int VK_F4 = 0x73;
    private const int VK_F5 = 0x74;
    private const int VK_F6 = 0x75;
    private const int VK_F7 = 0x76;
    private const int VK_F8 = 0x77;
    private const int VK_F9 = 0x78;
    private const int VK_F10 = 0x79;
    private const int VK_F11 = 0x7A;
    private const int VK_F12 = 0x7B;
    private const int VK_NUMLOCK = 0x90;
    private const int VK_SCROLL = 0x91;    // Scroll Lock

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    #endregion

    private IntPtr _hookHandle = IntPtr.Zero;
    private LowLevelKeyboardProc? _hookProc;
    private bool _disposed;
    private System.Windows.Threading.DispatcherTimer? _watchdog;

    /// <summary>
    /// Set to the main window's HWND after the window is loaded.
    /// When set, key blocking only applies while that window is the foreground window.
    /// </summary>
    public IntPtr MainWindowHandle { get; set; } = IntPtr.Zero;

    private bool IsAppForeground =>
        MainWindowHandle == IntPtr.Zero ||
        GetForegroundWindow() == MainWindowHandle ||
        GetAncestor(GetForegroundWindow(), GA_ROOT) == MainWindowHandle;

    /// <summary>
    /// Event fired when a valid typing key is pressed. 
    /// The char parameter is the character to insert (or '\b' for backspace, '\x7F' for delete).
    /// </summary>
    public event Action<KeyEventInfo>? KeyPressed;

    public class KeyEventInfo
    {
        public int VirtualKey { get; init; }
        public char Character { get; init; }
        public bool IsBackspace => VirtualKey == VK_BACK;
        public bool IsDelete => VirtualKey == VK_DELETE;
        public bool IsEnter => VirtualKey == VK_RETURN;
    }

    public void Install()
    {
        if (_hookHandle != IntPtr.Zero) return;

        _hookProc = HookCallback;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule!;
        _hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, GetModuleHandle(curModule.ModuleName), 0);

        if (_hookHandle == IntPtr.Zero)
        {
            Logger.Log($"[KeyboardHook] FAILED to install. Error: {Marshal.GetLastWin32Error()}");
            throw new InvalidOperationException($"Failed to install keyboard hook. Error: {Marshal.GetLastWin32Error()}");
        }
        
        Logger.Log($"[KeyboardHook] Installed. Handle=0x{_hookHandle:X}");
        StartWatchdog();
    }

    /// <summary>
    /// Windows silently removes WH_KEYBOARD_LL hooks that exceed LowLevelHooksTimeout
    /// (~300ms on Windows 7+). There is no notification to the app.
    /// This watchdog periodically reinstalls the hook to guarantee it stays alive.
    /// </summary>
    private void StartWatchdog()
    {
        _watchdog = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(10)
        };
        _watchdog.Tick += (_, _) =>
        {
            if (_disposed || _hookProc == null) return;
            
            var oldHandle = _hookHandle;
            if (_hookHandle != IntPtr.Zero)
                UnhookWindowsHookEx(_hookHandle);

            using var curProcess = Process.GetCurrentProcess();
            using var curModule = curProcess.MainModule!;
            _hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, GetModuleHandle(curModule.ModuleName), 0);
            
            Logger.Log($"[KeyboardHook] Watchdog reinstall. Old=0x{oldHandle:X} New=0x{_hookHandle:X} Error={((_hookHandle==IntPtr.Zero)?Marshal.GetLastWin32Error():0)}");
        };
        _watchdog.Start();
    }

    public void Uninstall()
    {
        _watchdog?.Stop();
        _watchdog = null;
        
        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0)
            return CallNextHookEx(_hookHandle, nCode, wParam, lParam);

        var hookStruct = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
        int vkCode = (int)hookStruct.vkCode;
        int msg = (int)wParam;

        bool isKeyDown = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
        bool isAltHeld = (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;
        bool isCtrlHeld = (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
        bool isShiftHeld = (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;

        // SECRET EXIT: Ctrl+Shift+Delete — always works regardless of foreground state
        if (isKeyDown && vkCode == VK_DELETE && isCtrlHeld && isShiftHeld)
        {
            Logger.Log($"[KeyboardHook] EXIT combo detected");
            System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
            {
                System.Windows.Application.Current.Shutdown();
            });
            return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        // SYSTEM KEY BLOCKING — always, regardless of foreground state.
        // The app is always visually covering the screen; system shortcuts are never useful.
        // Exception: Ctrl+Alt+Del cannot be intercepted (Windows kernel-level SAS).

        // BLOCK: Windows keys
        if (vkCode == VK_LWIN || vkCode == VK_RWIN)
            return (IntPtr)1;

        // BLOCK: Alt+Tab, Alt+Esc, Alt+F4
        if (isAltHeld && (vkCode == VK_TAB || vkCode == VK_ESCAPE || vkCode == VK_F4))
            return (IntPtr)1;

        // BLOCK: Ctrl+Esc (Start menu)
        if (isCtrlHeld && vkCode == VK_ESCAPE)
            return (IntPtr)1;

        // BLOCK: All function keys F1-F12
        if (vkCode >= VK_F1 && vkCode <= VK_F12)
            return (IntPtr)1;

        // BLOCK: Tab, Escape alone
        if (vkCode == VK_TAB || vkCode == VK_ESCAPE)
            return (IntPtr)1;

        // BLOCK: Print Screen, Pause, context menu key
        if (vkCode == VK_SNAPSHOT || vkCode == VK_PAUSE || vkCode == VK_APPS)
            return (IntPtr)1;

        // BLOCK: Insert, Page Up/Down, Home, End, arrow keys
        if (vkCode == VK_INSERT || vkCode == VK_PRIOR || vkCode == VK_NEXT || vkCode == VK_HOME || vkCode == VK_END
            || vkCode == VK_LEFT || vkCode == VK_UP || vkCode == VK_RIGHT || vkCode == VK_DOWN)
            return (IntPtr)1;

        // BLOCK: Any Ctrl+key combo except Ctrl+Shift+Del (already handled above)
        if (isCtrlHeld)
            return (IntPtr)1;

        // BLOCK: Any Alt+key combo
        if (isAltHeld)
            return (IntPtr)1;

        // Let modifier-only keys pass through silently (needed for Shift/CapsLock to work)
        if (vkCode == VK_SHIFT || vkCode == VK_CONTROL || vkCode == VK_MENU ||
            vkCode == VK_CAPITAL || vkCode == VK_NUMLOCK || vkCode == VK_SCROLL)
            return CallNextHookEx(_hookHandle, nCode, wParam, lParam);

        // TYPING KEY HANDLING — always, regardless of foreground state
        if (!isKeyDown)
            return CallNextHookEx(_hookHandle, nCode, wParam, lParam);

        char ch = '\0';

        if (vkCode == VK_BACK)  { KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = '\b'   }); return (IntPtr)1; }
        if (vkCode == VK_DELETE){ KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = '\x7F' }); return (IntPtr)1; }
        if (vkCode == VK_RETURN){ KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = '\n'   }); return (IntPtr)1; }
        if (vkCode == VK_SPACE) { KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = ' '    }); return (IntPtr)1; }

        // Letters A-Z
        if (vkCode >= 0x41 && vkCode <= 0x5A)
        {
            bool capsLock = (GetAsyncKeyState(VK_CAPITAL) & 0x0001) != 0;
            ch = (isShiftHeld ^ capsLock) ? (char)vkCode : (char)(vkCode + 32);
            KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = ch });
            return (IntPtr)1;
        }

        // Numbers 0-9
        if (vkCode >= 0x30 && vkCode <= 0x39)
        {
            char[] shiftSymbols = { ')', '!', '@', '#', '$', '%', '^', '&', '*', '(' };
            ch = isShiftHeld ? shiftSymbols[vkCode - 0x30] : (char)vkCode;
            KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = ch });
            return (IntPtr)1;
        }

        // Numpad 0-9
        if (vkCode >= 0x60 && vkCode <= 0x69) { ch = (char)('0' + (vkCode - 0x60)); KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = ch }); return (IntPtr)1; }

        // Numpad operators
        ch = vkCode switch { 0x6A => '*', 0x6B => '+', 0x6D => '-', 0x6E => '.', 0x6F => '/', _ => '\0' };
        if (ch != '\0') { KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = ch }); return (IntPtr)1; }

        // OEM punctuation
        ch = (vkCode, isShiftHeld) switch
        {
            (0xBA, false) => ';',  (0xBA, true) => ':',
            (0xBB, false) => '=',  (0xBB, true) => '+',
            (0xBC, false) => ',',  (0xBC, true) => '<',
            (0xBD, false) => '-',  (0xBD, true) => '_',
            (0xBE, false) => '.',  (0xBE, true) => '>',
            (0xBF, false) => '/',  (0xBF, true) => '?',
            (0xC0, false) => '`',  (0xC0, true) => '~',
            (0xDB, false) => '[',  (0xDB, true) => '{',
            (0xDC, false) => '\\', (0xDC, true) => '|',
            (0xDD, false) => ']',  (0xDD, true) => '}',
            (0xDE, false) => '\'', (0xDE, true) => '"',
            _ => '\0'
        };
        if (ch != '\0') { KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = ch }); return (IntPtr)1; }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

                // Enter
                if (vkCode == VK_RETURN)
                {
                    KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = '\n' });
                    return (IntPtr)1;
                }

                // Space
                if (vkCode == VK_SPACE)
                {
                    KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = ' ' });
                    return (IntPtr)1;
                }

                // Letters A-Z (0x41 - 0x5A)
                if (vkCode >= 0x41 && vkCode <= 0x5A)
                {
                    bool capsLock = (GetAsyncKeyState(VK_CAPITAL) & 0x0001) != 0;
                    bool uppercase = isShiftHeld ^ capsLock;
                    ch = uppercase ? (char)vkCode : (char)(vkCode + 32);
                    KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = ch });
                    return (IntPtr)1;
                }

                // Numbers 0-9 (0x30 - 0x39) and their shift symbols
                if (vkCode >= 0x30 && vkCode <= 0x39)
                {
                    if (isShiftHeld)
                    {
                        // Shift+number gives symbols: )!@#$%^&*(
                        char[] shiftSymbols = { ')', '!', '@', '#', '$', '%', '^', '&', '*', '(' };
                        ch = shiftSymbols[vkCode - 0x30];
                    }
                    else
                    {
                        ch = (char)vkCode;
                    }
                    KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = ch });
                    return (IntPtr)1;
                }

                // Numpad 0-9 (0x60 - 0x69)
                if (vkCode >= 0x60 && vkCode <= 0x69)
                {
                    ch = (char)('0' + (vkCode - 0x60));
                    KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = ch });
                    return (IntPtr)1;
                }

                // Numpad operators
                ch = vkCode switch
                {
                    0x6A => '*', // Multiply
                    0x6B => '+', // Add
                    0x6D => '-', // Subtract
                    0x6E => '.', // Decimal
                    0x6F => '/', // Divide
                    _ => '\0'
                };
                if (ch != '\0')
                {
                    KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = ch });
                    return (IntPtr)1;
                }

                // OEM keys (punctuation) - US keyboard layout
                // These vary by keyboard layout but we'll handle US standard
                ch = (vkCode, isShiftHeld) switch
                {
                    (0xBA, false) => ';',   // OEM_1 (;:)
                    (0xBA, true) => ':',
                    (0xBB, false) => '=',   // OEM_PLUS (=+)
                    (0xBB, true) => '+',
                    (0xBC, false) => ',',   // OEM_COMMA (,<)
                    (0xBC, true) => '<',
                    (0xBD, false) => '-',   // OEM_MINUS (-_)
                    (0xBD, true) => '_',
                    (0xBE, false) => '.',   // OEM_PERIOD (.>)
                    (0xBE, true) => '>',
                    (0xBF, false) => '/',   // OEM_2 (/?)
                    (0xBF, true) => '?',
                    (0xC0, false) => '`',   // OEM_3 (`~)
                    (0xC0, true) => '~',
                    (0xDB, false) => '[',   // OEM_4 ([{)
                    (0xDB, true) => '{',
                    (0xDC, false) => '\\',  // OEM_5 (\|)
                    (0xDC, true) => '|',
                    (0xDD, false) => ']',   // OEM_6 (]})
                    (0xDD, true) => '}',
                    (0xDE, false) => '\'',  // OEM_7 ('")
                    (0xDE, true) => '"',
                    _ => '\0'
                };
                if (ch != '\0')
                {
                    KeyPressed?.Invoke(new KeyEventInfo { VirtualKey = vkCode, Character = ch });
                    return (IntPtr)1;
                }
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

    ~KeyboardHook()
    {
        Dispose();
    }
}
