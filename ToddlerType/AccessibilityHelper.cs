using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace ToddlerType;

/// <summary>
/// Disables Windows accessibility shortcut keys (StickyKeys, FilterKeys, ToggleKeys)
/// to prevent popups when toddlers mash Shift repeatedly, etc.
/// Based on Microsoft's official guidance for games.
///
/// Crash safety: original settings are persisted to disk before being changed.
/// On the next launch, any saved settings are restored before we disable again.
/// This ensures a crash or force-kill cannot permanently disable accessibility shortcuts.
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

    private const uint SKF_STICKYKEYSON  = 0x00000001;
    private const uint SKF_HOTKEYACTIVE  = 0x00000004;
    private const uint SKF_CONFIRMHOTKEY = 0x00000008;

    private const uint TKF_TOGGLEKEYSON  = 0x00000001;
    private const uint TKF_HOTKEYACTIVE  = 0x00000004;
    private const uint TKF_CONFIRMHOTKEY = 0x00000008;

    private const uint FKF_FILTERKEYSON  = 0x00000001;
    private const uint FKF_HOTKEYACTIVE  = 0x00000004;
    private const uint FKF_CONFIRMHOTKEY = 0x00000008;

    [StructLayout(LayoutKind.Sequential)]
    private struct STICKYKEYS { public uint cbSize; public uint dwFlags; }

    [StructLayout(LayoutKind.Sequential)]
    private struct TOGGLEKEYS { public uint cbSize; public uint dwFlags; }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILTERKEYS
    {
        public uint cbSize; public uint dwFlags;
        public uint iWaitMSec; public uint iDelayMSec;
        public uint iRepeatMSec; public uint iBounceMSec;
    }

    #endregion

    // Persisted to disk so a crash can't leave shortcuts disabled permanently
    private record SavedSettings(uint StickyFlags, uint ToggleFlags, uint FilterFlags);

    private static readonly string _savePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ToddlerType", "accessibility_backup.json");

    private static STICKYKEYS _originalStickyKeys;
    private static TOGGLEKEYS _originalToggleKeys;
    private static FILTERKEYS _originalFilterKeys;
    private static bool _saved;

    /// <summary>
    /// Saves current accessibility settings to disk, then disables the hotkeys
    /// (only if the feature itself isn't already enabled by the user).
    /// Call at startup. If the app crashed last time, restores first.
    /// </summary>
    public static void DisableAccessibilityShortcuts()
    {
        // If a previous run crashed without restoring, clean that up first
        RestoreFromDiskIfNeeded();

        // Read current settings
        _originalStickyKeys = new STICKYKEYS { cbSize = (uint)Marshal.SizeOf<STICKYKEYS>() };
        _originalToggleKeys = new TOGGLEKEYS { cbSize = (uint)Marshal.SizeOf<TOGGLEKEYS>() };
        _originalFilterKeys = new FILTERKEYS { cbSize = (uint)Marshal.SizeOf<FILTERKEYS>() };

        SystemParametersInfo(SPI_GETSTICKYKEYS, _originalStickyKeys.cbSize, ref _originalStickyKeys, 0);
        SystemParametersInfo(SPI_GETTOGGLEKEYS, _originalToggleKeys.cbSize, ref _originalToggleKeys, 0);
        SystemParametersInfo(SPI_GETFILTERKEYS, _originalFilterKeys.cbSize, ref _originalFilterKeys, 0);

        // Persist to disk BEFORE changing anything — if we crash mid-change, we can still restore
        PersistToDisk();
        _saved = true;

        // Disable hotkeys only if the feature isn't already on (user may rely on it)
        if ((_originalStickyKeys.dwFlags & SKF_STICKYKEYSON) == 0)
        {
            var sk = _originalStickyKeys;
            sk.dwFlags &= ~SKF_HOTKEYACTIVE;
            sk.dwFlags &= ~SKF_CONFIRMHOTKEY;
            SystemParametersInfo(SPI_SETSTICKYKEYS, sk.cbSize, ref sk, 0);
        }

        if ((_originalToggleKeys.dwFlags & TKF_TOGGLEKEYSON) == 0)
        {
            var tk = _originalToggleKeys;
            tk.dwFlags &= ~TKF_HOTKEYACTIVE;
            tk.dwFlags &= ~TKF_CONFIRMHOTKEY;
            SystemParametersInfo(SPI_SETTOGGLEKEYS, tk.cbSize, ref tk, 0);
        }

        if ((_originalFilterKeys.dwFlags & FKF_FILTERKEYSON) == 0)
        {
            var fk = _originalFilterKeys;
            fk.dwFlags &= ~FKF_HOTKEYACTIVE;
            fk.dwFlags &= ~FKF_CONFIRMHOTKEY;
            SystemParametersInfo(SPI_SETFILTERKEYS, fk.cbSize, ref fk, 0);
        }
    }

    /// <summary>
    /// Restores the original accessibility settings and deletes the on-disk backup.
    /// Call on clean shutdown.
    /// </summary>
    public static void RestoreAccessibilityShortcuts()
    {
        if (!_saved) return;

        SystemParametersInfo(SPI_SETSTICKYKEYS, _originalStickyKeys.cbSize, ref _originalStickyKeys, 0);
        SystemParametersInfo(SPI_SETTOGGLEKEYS, _originalToggleKeys.cbSize, ref _originalToggleKeys, 0);
        SystemParametersInfo(SPI_SETFILTERKEYS, _originalFilterKeys.cbSize, ref _originalFilterKeys, 0);

        _saved = false;
        DeleteDiskBackup();
    }

    /// <summary>
    /// If the app crashed last time, the disk backup will still exist.
    /// Restore from it and delete it so this run starts clean.
    /// </summary>
    private static void RestoreFromDiskIfNeeded()
    {
        if (!File.Exists(_savePath)) return;

        try
        {
            var json = File.ReadAllText(_savePath);
            var saved = JsonSerializer.Deserialize<SavedSettings>(json);
            if (saved == null) return;

            var sk = new STICKYKEYS { cbSize = (uint)Marshal.SizeOf<STICKYKEYS>(), dwFlags = saved.StickyFlags };
            var tk = new TOGGLEKEYS { cbSize = (uint)Marshal.SizeOf<TOGGLEKEYS>(), dwFlags = saved.ToggleFlags };
            var fk = new FILTERKEYS { cbSize = (uint)Marshal.SizeOf<FILTERKEYS>(), dwFlags = saved.FilterFlags };

            SystemParametersInfo(SPI_SETSTICKYKEYS, sk.cbSize, ref sk, 0);
            SystemParametersInfo(SPI_SETTOGGLEKEYS, tk.cbSize, ref tk, 0);
            SystemParametersInfo(SPI_SETFILTERKEYS, fk.cbSize, ref fk, 0);
        }
        catch
        {
            // If the file is corrupt, just delete it — better than leaving it unread
        }
        finally
        {
            DeleteDiskBackup();
        }
    }

    private static void PersistToDisk()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_savePath)!);
            var saved = new SavedSettings(
                _originalStickyKeys.dwFlags,
                _originalToggleKeys.dwFlags,
                _originalFilterKeys.dwFlags);
            File.WriteAllText(_savePath, JsonSerializer.Serialize(saved));
        }
        catch
        {
            // Non-fatal — we tried. The in-memory path still works for clean exits.
        }
    }

    private static void DeleteDiskBackup()
    {
        try { File.Delete(_savePath); } catch { }
    }
}
