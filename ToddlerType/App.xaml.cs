using System.Windows;

namespace ToddlerType;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        
        // Restore accessibility settings if the app crashes —
        // the disk backup handles the case where even this handler doesn't run
        AppDomain.CurrentDomain.UnhandledException += (_, _) =>
            AccessibilityHelper.RestoreAccessibilityShortcuts();
        
        DispatcherUnhandledException += (_, _) =>
            AccessibilityHelper.RestoreAccessibilityShortcuts();
    }
}
