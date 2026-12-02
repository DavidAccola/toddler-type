using System.Windows;

namespace ToddlerType;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Prevent auto-shutdown when no windows are open during the async update check gap
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // Restore settings if the app crashes.
        AppDomain.CurrentDomain.UnhandledException += (_, _) =>
            AccessibilityHelper.RestoreAccessibilityShortcuts();
        DispatcherUnhandledException += (_, _) =>
            AccessibilityHelper.RestoreAccessibilityShortcuts();

        // Run startup asynchronously
        Dispatcher.InvokeAsync(RunStartupAsync);
    }

    private async System.Threading.Tasks.Task RunStartupAsync()
    {
        // Pre-launch update check — 2 second timeout, silently skipped on failure
        try
        {
            var newVersion = await UpdateChecker.CheckWithTimeoutAsync(TimeSpan.FromSeconds(2));
            if (newVersion != null)
            {
                var dialog = new UpdateDialog(newVersion);
                dialog.ShowDialog();
                if (dialog.ShouldUpdate)
                {
                    UpdateChecker.OpenReleasesPage();
                    Shutdown();
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Log($"[Update] Pre-launch check failed: {ex.Message}");
        }

        // Switch to normal shutdown mode and show the main window
        ShutdownMode = ShutdownMode.OnLastWindowClose;
        var mainWindow = new MainWindow();
        mainWindow.Show();
    }
}
