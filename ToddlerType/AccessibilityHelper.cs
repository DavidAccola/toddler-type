using System.Runtime.InteropServices;

namespace ToddlerType;

/// <summary>
/// Disables Windows accessibility shortcut keys (StickyKeys, FilterKeys, ToggleKeys)
/// to prevent popups when toddlers mash Shift repeatedly, etc.
/// Based on Microsoft's official guidance for games.
/// </summary>
public static class AccessibilityHelper
{
    #region P/Invoke

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref STICKYKEYS pvParam, uint fWinIni);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref TOGGLEKEYS pvParam, uint fWinIni);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref FILTERKEYS pvParam, uint fWinIni);

    private const uint SPI_GETSTICKYKEYS = 0x003A;
    private const uint SPI_SETSTICKYKEYS = 0x003B;
    private const uint SPI_GETTOGGLEKEYS = 0x0034;
    private const uint SPI_SETTOGGLEKEYS = 0x0035;
    private const uint SPI_GETFILTERKEYS = 0x0032;
    private const uint SPI_SETFILTERKEYS = 0x0033;

    private const uint SKF_STICKYKEYSON = 0x00000001;
    private const uint SKF_HOTKEYACTIVE = 0x00000004;
    private const uint SKF_CONFIRMHOTKEY = 0x00000008;

    private const uint TKF_TOGGLEKEYSON = 0x00000001;
    private const uint TKF_HOTKEYACTIVE = 0x00000004;
    private const uint TKF_CONFIRMHOTKEY = 0x00000008;

    private const uint FKF_FILTERKEYSON = 0x00000001;
    private const uint FKF_HOTKEYACTIVE = 0x00000004;
    private const uint FKF_CONFIRMHOTKEY = 0x00000008;

    [StructLayout(LayoutKind.Sequential)]
    private struct STICKYKEYS
    {
        public uint cbSize;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TOGGLEKEYS
    {
        public uint cbSize;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILTERKEYS
    {
        public uint cbSize;
        public uint dwFlags;
        public uint iWaitMSec;
        public uint iDelayMSec;
        public uint iRepeatMSec;
        public uint iBounceMSec;
    }

    #endregion

    private static STICKYKEYS _originalStickyKeys;
    private static TOGGLEKEYS _originalToggleKeys;
    private static FILTERKEYS _originalFilterKeys;
    private static bool _saved;

    /// <summary>
    /// Saves the current accessibility settings and disables the hotkeys
    /// (but only if the feature itself isn't already enabled).
    /// </summary>
    public static void DisableAccessibilityShortcuts()
    {
        // Save original settings
        _originalStickyKeys = new STICKYKEYS { cbSize = (uint)Marshal.SizeOf<STICKYKEYS>() };
        _originalToggleKeys = new TOGGLEKEYS { cbSize = (uint)Marshal.SizeOf<TOGGLEKEYS>() };
        _originalFilterKeys = new FILTERKEYS { cbSize = (uint)Marshal.SizeOf<FILTERKEYS>() };

        SystemParametersInfo(SPI_GETSTICKYKEYS, _originalStickyKeys.cbSize, ref _originalStickyKeys, 0);
        SystemParametersInfo(SPI_GETTOGGLEKEYS, _originalToggleKeys.cbSize, ref _originalToggleKeys, 0);
        SystemParametersInfo(SPI_GETFILTERKEYS, _originalFilterKeys.cbSize, ref _originalFilterKeys, 0);

        _saved = true;

        // Disable StickyKeys hotkey if StickyKeys isn't already on
        if ((_originalStickyKeys.dwFlags & SKF_STICKYKEYSON) == 0)
        {
            var sk = _originalStickyKeys;
            sk.dwFlags &= ~SKF_HOTKEYACTIVE;
            sk.dwFlags &= ~SKF_CONFIRMHOTKEY;
            SystemParametersInfo(SPI_SETSTICKYKEYS, sk.cbSize, ref sk, 0);
        }

        // Disable ToggleKeys hotkey if ToggleKeys isn't already on
        if ((_originalToggleKeys.dwFlags & TKF_TOGGLEKEYSON) == 0)
        {
            var tk = _originalToggleKeys;
            tk.dwFlags &= ~TKF_HOTKEYACTIVE;
            tk.dwFlags &= ~TKF_CONFIRMHOTKEY;
            SystemParametersInfo(SPI_SETTOGGLEKEYS, tk.cbSize, ref tk, 0);
        }

        // Disable FilterKeys hotkey if FilterKeys isn't already on
        if ((_originalFilterKeys.dwFlags & FKF_FILTERKEYSON) == 0)
        {
            var fk = _originalFilterKeys;
            fk.dwFlags &= ~FKF_HOTKEYACTIVE;
            fk.dwFlags &= ~FKF_CONFIRMHOTKEY;
            SystemParametersInfo(SPI_SETFILTERKEYS, fk.cbSize, ref fk, 0);
        }
    }

    /// <summary>
    /// Restores the original accessibility settings.
    /// </summary>
    public static void RestoreAccessibilityShortcuts()
    {
        if (!_saved) return;

        SystemParametersInfo(SPI_SETSTICKYKEYS, _originalStickyKeys.cbSize, ref _originalStickyKeys, 0);
        SystemParametersInfo(SPI_SETTOGGLEKEYS, _originalToggleKeys.cbSize, ref _originalToggleKeys, 0);
        SystemParametersInfo(SPI_SETFILTERKEYS, _originalFilterKeys.cbSize, ref _originalFilterKeys, 0);

        _saved = false;
    }
}
