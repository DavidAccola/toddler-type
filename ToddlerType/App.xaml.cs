using System.Windows;

namespace ToddlerType;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        
        // Restore settings if the app crashes.
        // LockScreenHelper also has disk-based crash recovery (restores on next launch).
        AppDomain.CurrentDomain.UnhandledException += (_, _) =>
            AccessibilityHelper.RestoreAccessibilityShortcuts();
        
        DispatcherUnhandledException += (_, _) =>
            AccessibilityHelper.RestoreAccessibilityShortcuts();
    }
}
