using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BlockCircuit;

/// <summary>Checks the GitHub Releases of this repository for a newer MSI and installs it. Windows installed builds only.</summary>
public static class Updater
{
    public enum Phase { Idle, Checking, UpToDate, Available, Downloading, Launching, Failed }
    const string Repository = "onecu-21/blockcircuit", AssetName = "BlockCircuit-client-win-x64.msi";
    static readonly HttpClient Http = CreateClient();
    static readonly object Gate = new();
    static Phase phase = Phase.Idle;
    static string message = "";
    static int latestBuild;
    static string? msiUrl, shaUrl;

    /// <summary>The CI run number baked into the assembly version (0.1.N; the older 1.0.N is still recognized); 0 for local builds, which never self-update.</summary>
    public static int CurrentBuild { get; } = ParseBuild(Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
    public static bool Supported => OperatingSystem.IsWindows() && CurrentBuild > 0;
    public static Phase State { get { lock (Gate) return phase; } }
    public static string Message { get { lock (Gate) return message; } }
    public static int LatestBuild { get { lock (Gate) return latestBuild; } }

    static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("BlockCircuit-Updater");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    internal static int ParseBuild(string? version)
    {
        if (version is null) return 0;
        var m = Regex.Match(version, @"^(?:0\.1|1\.0)\.(\d+)");
        return m.Success && int.TryParse(m.Groups[1].Value, out int n) ? n : 0;
    }

    /// <summary>Reads a release JSON and returns the build, MSI URL and checksum URL, or null when the release has no installer.</summary>
    internal static (int Build, string Msi, string? Sha)? ParseRelease(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
        var m = tag is null ? null : Regex.Match(tag, @"^main-(\d+)-\d+$");
        if (m is null || !m.Success || !root.TryGetProperty("assets", out var assets)) return null;
        string? msi = null, sha = null;
        foreach (var asset in assets.EnumerateArray())
        {
            string? name = asset.GetProperty("name").GetString(), url = asset.GetProperty("browser_download_url").GetString();
            if (name == AssetName) msi = url; else if (name == AssetName + ".sha256") sha = url;
        }
        return msi is null ? null : (int.Parse(m.Groups[1].Value), msi, sha);
    }

    static void Set(Phase next, string text) { lock (Gate) { phase = next; message = text; } }

    public static void CheckInBackground()
    {
        if (!Supported || State is Phase.Checking or Phase.Downloading or Phase.Launching) return;
        Set(Phase.Checking, "Checking for updates...");
        _ = Task.Run(async () =>
        {
            try
            {
                var release = ParseRelease(await Http.GetStringAsync($"https://api.github.com/repos/{Repository}/releases/latest"));
                if (release is null || release.Value.Build <= CurrentBuild) { Set(Phase.UpToDate, "Up to date."); return; }
                lock (Gate) { latestBuild = release.Value.Build; msiUrl = release.Value.Msi; shaUrl = release.Value.Sha; }
                Set(Phase.Available, $"Update available: v0.1.{release.Value.Build} (current v0.1.{CurrentBuild}).");
            }
            catch (Exception e) { Set(Phase.Failed, "Update check failed: " + e.Message); }
        });
    }

    /// <summary>Downloads the installer, verifies its SHA-256, and starts it. Completes true when msiexec was launched and the game should exit.</summary>
    public static void InstallInBackground(Action onLaunched)
    {
        string? url, sha;
        lock (Gate) { if (phase != Phase.Available) return; url = msiUrl; sha = shaUrl; phase = Phase.Downloading; message = "Downloading update..."; }
        _ = Task.Run(async () =>
        {
            try
            {
                if (url is null || sha is null) throw new InvalidOperationException("The release has no checksum file.");
                string dir = Path.Combine(Path.GetTempPath(), "BlockCircuitUpdate");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, AssetName);
                await using (var file = File.Create(path))
                await using (var stream = await Http.GetStreamAsync(url)) await stream.CopyToAsync(file);
                string expected = (await Http.GetStringAsync(sha)).Split(' ', StringSplitOptions.RemoveEmptyEntries)[0].Trim().ToLowerInvariant();
                string actual = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path))).ToLowerInvariant();
                if (expected != actual) { File.Delete(path); throw new InvalidDataException("Checksum mismatch; the download was discarded."); }
                Set(Phase.Launching, "Starting installer...");
                // msiexec asks for administrator rights itself; /passive shows progress only.
                Process.Start(new ProcessStartInfo("msiexec.exe", $"/i \"{path}\" /passive") { UseShellExecute = true });
                onLaunched();
            }
            catch (Exception e) { Set(Phase.Failed, "Update failed: " + e.Message); }
        });
    }
}
