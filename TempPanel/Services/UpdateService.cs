using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace TempPanel.Services;

/// <summary>
/// Actualizaciones vía GitHub Releases (gratuito, sin claves ni telemetría).
/// Solo contacta con la red cuando el usuario pulsa "Buscar actualizaciones"
/// o activa la comprobación automática (desactivada por defecto).
/// </summary>
public sealed class UpdateInfo
{
    public string Tag { get; set; } = "";
    public Version Version { get; set; } = new(0, 0, 0);
    public string SetupUrl { get; set; } = "";
    public string Notes { get; set; } = "";
}

public sealed class CheckResult
{
    public UpdateInfo? Info { get; set; }
    public bool NoReleases { get; set; }
    public bool Error { get; set; }
}

public static class UpdateService
{
    public const string RepoOwner = "aldrinnicolassalazaravilas-collab";
    public const string RepoName = "Temp-panel";
    public const string AssetPrefix = "TempPanel-Setup-x64";
    public const string LegacyAssetName = AssetPrefix + ".exe";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    static UpdateService()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("TempPanel");
        Http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    public static string ApiUrl =>
        $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";

    public static Version Current()
    {
        var v = typeof(UpdateService).Assembly.GetName().Version;
        return v == null ? new Version(1, 0, 0) : new Version(v.Major, v.Minor, v.Build);
    }

    /// <returns>info si hay versión nueva; null si está al día o sin red.</returns>
    public static async Task<CheckResult> CheckAsync()
    {
        try
        {
            using var res = await Http.GetAsync(ApiUrl);
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound)
                return new CheckResult { NoReleases = true };
            if (!res.IsSuccessStatusCode) return new CheckResult { Error = true };
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            var root = doc.RootElement;
            string tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
            var ver = ParseTag(tag);
            if (ver == null) return new CheckResult { Error = true };
            if (!IsNewer(Current(), ver)) return new CheckResult();
            string url = FindSetupUrl(root, tag);
            if (string.IsNullOrEmpty(url)) return new CheckResult { Error = true };
            string notes = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
            return new CheckResult { Info = new UpdateInfo { Tag = tag, Version = ver, SetupUrl = url, Notes = notes } };
        }
        catch
        {
            return new CheckResult { Error = true }; // la app sigue local; la interfaz informa el fallo
        }
    }

    private static string FindSetupUrl(JsonElement release, string tag)
    {
        if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            return "";

        foreach (var asset in assets.EnumerateArray())
        {
            string name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            if (!IsSetupAsset(name, tag)) continue;
            if (asset.TryGetProperty("browser_download_url", out var u))
                return u.GetString() ?? "";
        }
        return "";
    }

    public static bool IsSetupAsset(string name, string tag)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        string versionedName = $"{AssetPrefix}-{tag.Trim()}.exe";
        return name.Equals(versionedName, StringComparison.OrdinalIgnoreCase) ||
               name.Equals(LegacyAssetName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Descarga el instalador a %TEMP% y lo lanza. El llamador cierra la app.</summary>
    public static string? LastDownloadedPath { get; private set; }

    public static async Task<string?> DownloadAndLaunchAsync(string url, string tag)
    {
        LastDownloadedPath = null;
        string? dest = null;
        try
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            string safe = new(string.Concat(tag.Where(c => char.IsLetterOrDigit(c) || c is '.' or '-')));
            // Nombre único por descarga: evita chocar con el escaneo del antivirus
            // de una descarga anterior del mismo archivo.
            dest = Path.Combine(Path.GetTempPath(),
                $"TempPanel-Setup-{safe}-{DateTime.Now:yyyyMMdd-HHmmss}.exe");
            using var res = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            if (!res.IsSuccessStatusCode) return null;
            await using (var net = await res.Content.ReadAsStreamAsync())
            await using (var file = File.Create(dest))
            {
                await net.CopyToAsync(file);
            }
            if (new FileInfo(dest).Length < 1024 * 1024)
            {
                Sensors.AppLogger.Error("Update download: archivo demasiado pequeño, posible descarga corrupta.");
                return null;
            }
            LastDownloadedPath = dest;
            return await LaunchWithRetriesAsync(dest) ? dest : null;
        }
        catch (Exception ex)
        {
            Sensors.AppLogger.Error("Update download: " + ex.Message);
            return null;
        }
    }

    /// <summary>Quita la marca de web (MOTW) para menos fricción con SmartScreen.</summary>
    public static void Unblock(string path)
    {
        try { File.Delete(path + ":Zone.Identifier"); }
        catch { }
    }

    /// <summary>Reintenta abrir un instalador ya descargado (botón Reintentar).</summary>
    public static async Task<bool> RetryLaunchAsync()
    {
        try
        {
            string? path = LastDownloadedPath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
            return await LaunchWithRetriesAsync(path);
        }
        catch (Exception ex)
        {
            Sensors.AppLogger.Error("Update retry: " + ex.Message);
            return false;
        }
    }

    private static async Task<bool> LaunchWithRetriesAsync(string dest)
    {
        // El antivirus suele escanear el exe nuevo y lo bloquea unos segundos;
        // reintenta con pausas en lugar de fallar a la primera (10 x 3 s).
        for (int i = 0; i < 10; i++)
        {
            try
            {
                Process.Start(new ProcessStartInfo(dest) { UseShellExecute = true });
                return true;
            }
            catch (Exception ex)
            {
                Sensors.AppLogger.Info($"Update launch reintento {i + 1}: " + ex.Message);
                if (i < 9) await Task.Delay(3000);
            }
        }
        Sensors.AppLogger.Error("Update download: no se pudo abrir el instalador tras 10 intentos: " + dest);
        return false;
    }

    public static Version? ParseTag(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        string t = tag.Trim().TrimStart('v', 'V');
        return Version.TryParse(t, out var v) ? v : null;
    }

    public static bool IsNewer(Version current, Version latest) => latest > current;
}
