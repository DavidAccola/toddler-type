using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace ToddlerType;

/// <summary>
/// Checks GitHub releases for a newer version and fires an event if one is available.
/// Runs entirely in the background — never blocks startup or typing.
/// </summary>
public static class UpdateChecker
{
    private const string ReleasesApiUrl = "https://api.github.com/repos/DavidAccola/toddler-type/releases/latest";
    private const string ReleasesPageUrl = "https://github.com/DavidAccola/toddler-type/releases/latest";

    /// <summary>Fired on the UI thread when a newer version is found on GitHub.</summary>
    public static event Action<string>? UpdateAvailable;

    /// <summary>
    /// Checks for updates in the background. Safe to call on startup.
    /// Will not throw — all errors are silently swallowed.
    /// </summary>
    public static void CheckInBackground(System.Windows.Threading.Dispatcher dispatcher)
    {
        Task.Run(async () =>
        {
            try
            {
                var current = GetCurrentVersion();
                if (current == null) return;

                using var http = new HttpClient();
                http.DefaultRequestHeaders.Add("User-Agent", "ToddlerType-UpdateChecker");
                http.Timeout = TimeSpan.FromSeconds(10);

                var json = await http.GetStringAsync(ReleasesApiUrl);
                using var doc = JsonDocument.Parse(json);

                if (!doc.RootElement.TryGetProperty("tag_name", out var tagElement)) return;
                var tag = tagElement.GetString()?.TrimStart('v');
                if (tag == null) return;

                if (!Version.TryParse(tag, out var latest)) return;
                if (latest <= current) return;

                Logger.Log($"[Update] New version available: {latest} (current: {current})");

                // Fire on UI thread
                dispatcher.BeginInvoke(() => UpdateAvailable?.Invoke(tag));
            }
            catch
            {
                // Network unavailable, rate limited, etc. — silently ignore
            }
        });
    }

    public static void OpenReleasesPage()
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = ReleasesPageUrl,
            UseShellExecute = true
        });
    }

    private static Version? GetCurrentVersion()
    {
        var v = Assembly.GetEntryAssembly()?.GetName().Version;
        // Strip the revision component (1.0.0.0 → 1.0.0)
        return v == null ? null : new Version(v.Major, v.Minor, v.Build);
    }
}
