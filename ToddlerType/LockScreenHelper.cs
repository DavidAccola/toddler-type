using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace ToddlerType;

/// <summary>
/// Disables Win+L (lock workstation) while ToddlerType is running.
///
/// Mechanism: sets HKCU\...\Policies\System\DisableLockWorkstation=1 on startup.
/// Win+L / Fn+F9 calls LockWorkStation() internally — when DisableLockWorkstation=1,
/// that call silently returns false and nothing happens.
///
/// Crash safety:
/// - Original value persisted to disk before changing.
/// - On SessionLock (screen locked despite our efforts, or via Ctrl+Alt+Del → Lock):
///   immediately restore so the locked session is properly secured.
/// - On SessionUnlock: re-disable so the toddler is protected again.
/// - On clean exit (Window_Closing): restore permanently.
/// - On next launch: disk backup checked and restored before anything else.
/// </summary>
public sealed class LockScreenHelper : IDisposable
{
    private const string RegPath = @"Software\Microsoft\Windows\CurrentVersion\Policies\System";
    private const string RegValue = "DisableLockWorkstation";

    private static readonly string _savePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ToddlerType", "lockscreen_backup.json");

    private record SavedState(int? OriginalValue);

    private int? _originalValue;
    private bool _disabled;
    private bool _disposed;
    private bool _permissionDenied; // stop retrying if registry is locked down

    // ── Public lifecycle ──────────────────────────────────────────────────────

    /// <summary>
    /// Call at startup. Restores any leftover state from a previous crash,
    /// then disables the lock workstation key and starts monitoring session events.
    /// </summary>
    public void Enable()
    {
        RestoreFromDiskIfNeeded();
        DisableLock();
        // Unsubscribe first to avoid double-subscription if called multiple times
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.SessionSwitch += OnSessionSwitch;
    }

    /// <summary>
    /// Call on clean exit. Restores the registry key and stops monitoring.
    /// </summary>
    public void Restore()
    {
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        RestoreLock("clean exit");
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            Restore();
            _disposed = true;
        }
    }

    // ── Session monitoring ────────────────────────────────────────────────────

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        switch (e.Reason)
        {
            case SessionSwitchReason.SessionLock:
                // Screen locked — restore the key so the locked session is secure.
                // If DisableLockWorkstation worked, this won't fire for Win+L.
                // If it fires anyway (Ctrl+Alt+Del → Lock, or timeout), restore immediately.
                Logger.Log($"[LockScreen] SessionLock detected — restoring registry for security");
                RestoreLock("SessionLock");
                break;

            case SessionSwitchReason.SessionUnlock:
                // User is back — disable the lock key again to protect the toddler
                Logger.Log($"[LockScreen] SessionUnlock detected — re-disabling lock");
                DisableLock();
                break;
        }
    }

    // ── Registry operations ───────────────────────────────────────────────────

    private void DisableLock()
    {
        if (_permissionDenied) return; // already know it won't work — don't keep trying

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegPath);
            var current = key?.GetValue(RegValue);
            _originalValue = current is int i ? i : null;

            PersistToDisk();

            key?.SetValue(RegValue, 1, RegistryValueKind.DWord);
            _disabled = true;

            Logger.Log($"[LockScreen] Disabled lock workstation. Original value: {(_originalValue?.ToString() ?? "not set")}");
        }
        catch (UnauthorizedAccessException)
        {
            _permissionDenied = true;
            Logger.Log("[LockScreen] Registry access denied — won't retry. Install as admin to enable Win+L blocking.");
        }
        catch (Exception ex)
        {
            Logger.Log($"[LockScreen] FAILED to disable: {ex.Message}");
        }
    }

    private void RestoreLock(string reason)
    {
        if (!_disabled) return;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegPath, writable: true);
            if (key != null)
            {
                if (_originalValue == null)
                    key.DeleteValue(RegValue, throwOnMissingValue: false);
                else
                    key.SetValue(RegValue, _originalValue.Value, RegistryValueKind.DWord);
            }

            _disabled = false;
            DeleteDiskBackup();
            Logger.Log($"[LockScreen] Restored ({reason}). Value: {(_originalValue?.ToString() ?? "deleted")}");
        }
        catch (Exception ex)
        {
            Logger.Log($"[LockScreen] FAILED to restore: {ex.Message}");
        }
    }

    // ── Disk persistence ──────────────────────────────────────────────────────

    private void PersistToDisk()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_savePath)!);
            File.WriteAllText(_savePath, JsonSerializer.Serialize(new SavedState(_originalValue)));
        }
        catch { }
    }

    private static void RestoreFromDiskIfNeeded()
    {
        if (!File.Exists(_savePath)) return;

        try
        {
            var json = File.ReadAllText(_savePath);
            var saved = JsonSerializer.Deserialize<SavedState>(json);
            if (saved == null) return;

            using var key = Registry.CurrentUser.OpenSubKey(RegPath, writable: true);
            if (key != null)
            {
                if (saved.OriginalValue == null)
                    key.DeleteValue(RegValue, throwOnMissingValue: false);
                else
                    key.SetValue(RegValue, saved.OriginalValue.Value, RegistryValueKind.DWord);
            }

            Logger.Log($"[LockScreen] Restored from disk backup (previous crash recovery). Value: {(saved.OriginalValue?.ToString() ?? "deleted")}");
        }
        catch (Exception ex)
        {
            Logger.Log($"[LockScreen] Failed to restore from disk: {ex.Message}");
        }
        finally
        {
            DeleteDiskBackup();
        }
    }

    private static void DeleteDiskBackup()
    {
        try { File.Delete(_savePath); } catch { }
    }
}
