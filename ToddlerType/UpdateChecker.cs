using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace ToddlerType;

/// <summary>
/// Checks GitHub releases for a newer version.
/// </summary>
public static class UpdateChecker
{
    private const string ReleasesApiUrl = "https://api.github.com/repos/DavidAccola/toddler-type/releases/latest";
    private const string ReleasesPageUrl = "https://github.com/DavidAccola/toddler-type/releases/latest";

    /// <summary>
    /// Checks GitHub for a newer version, with a hard timeout.
    /// Returns the new version string if one is available, null otherwise.
    /// Never throws — network errors return null silently.
    /// </summary>
    public static async Task<string?> CheckWithTimeoutAsync(TimeSpan timeout)
    {
        try
        {
            var current = GetCurrentVersion();
            Logger.Log($"[Update] Checking... current version: {current}");
            if (current == null) return null;

            using var cts = new System.Threading.CancellationTokenSource(timeout);
            using var http = new HttpClient();
            http.DefaultRequestHeaders.Add("User-Agent", "ToddlerType-UpdateChecker");
            http.Timeout = timeout;

            var json = await http.GetStringAsync(ReleasesApiUrl, cts.Token);
            using var doc = JsonDocument.Parse(json);

            if (!doc.RootElement.TryGetProperty("tag_name", out var tagElement)) return null;
            var tag = tagElement.GetString()?.TrimStart('v');
            if (tag == null) return null;

            if (!Version.TryParse(tag, out var latest)) return null;
            if (latest <= current) return null;

            Logger.Log($"[Update] New version available: {latest} (current: {current})");
            return tag;
        }
        catch (Exception ex)
        {
            Logger.Log($"[Update] Check failed: {ex.GetType().Name}: {ex.Message}");
            return null;
        }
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
        return v == null ? null : new Version(v.Major, v.Minor, v.Build);
    }
}
