using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using TempPanel.Sensors;

namespace TempPanel.Services;

public sealed class UpdateInfo
{
    public string Tag { get; set; } = "";
    public Version Version { get; set; } = new(0, 0, 0);
    // Se conserva el nombre para el puente de versiones anteriores de la interfaz.
    public string SetupUrl { get; set; } = "";
    public string Digest { get; set; } = "";
    public string Notes { get; set; } = "";
}

public sealed class CheckResult
{
    public UpdateInfo? Info { get; set; }
    public bool NoReleases { get; set; }
    public bool Error { get; set; }
}

/// <summary>Consulta Releases y prepara paquetes completos de actualización sin instalador.</summary>
public static class UpdateService
{
    public const string RepoOwner = "aldrinnicolassalazaravilas-collab";
    public const string RepoName = "Temp-panel";
    public const string AssetPrefix = "TempPanel-Setup-x64";
    public const string LegacyAssetName = AssetPrefix + ".exe";
    public const string PackagePrefix = "TempPanel-Update-x64-";
    private const long MaxDownloadBytes = 600L * 1024 * 1024;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };
    private static readonly SemaphoreSlim UpdateLock = new(1, 1);
    private static UpdateInfo? _available;
    public static string? LastDownloadedPath { get; private set; }

    static UpdateService()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("TempPanel");
        Http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    public static string ApiUrl => $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
    public static Version Current()
    {
        var v = typeof(UpdateService).Assembly.GetName().Version;
        return v == null ? new Version(1, 0, 0) : new Version(v.Major, v.Minor, v.Build);
    }

    public static async Task<CheckResult> CheckAsync()
    {
        _available = null;
        try
        {
            using var res = await Http.GetAsync(ApiUrl);
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return new CheckResult { NoReleases = true };
            if (!res.IsSuccessStatusCode) return new CheckResult { Error = true };
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            var root = doc.RootElement;
            string tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
            var version = ParseTag(tag);
            if (version == null) return new CheckResult { Error = true };
            if (!IsNewer(Current(), version)) return new CheckResult();
            if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
                return new CheckResult { Error = true };
            string expectedName = PackagePrefix + tag + ".zip";
            foreach (var asset in assets.EnumerateArray())
            {
                string name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                if (!name.Equals(expectedName, StringComparison.Ordinal)) continue;
                string url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : "";
                string digest = asset.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() ?? "" : "";
                if (!IsReleaseUrl(url, tag, expectedName) || !IsSha256(digest)) return new CheckResult { Error = true };
                _available = new UpdateInfo { Tag = tag, Version = version, SetupUrl = url, Digest = digest,
                    Notes = root.TryGetProperty("body", out var b) && b.ValueKind == JsonValueKind.String ? b.GetString() ?? "" : "" };
                return new CheckResult { Info = _available };
            }
            // Sin paquete o sin digest no se inicia un ejecutable desconocido.
            return new CheckResult { Error = true };
        }
        catch (Exception ex) { AppLogger.Error("Update check: " + ex.Message); return new CheckResult { Error = true }; }
    }

    private static bool IsReleaseUrl(string url, string tag, string name)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) || !uri.IsDefaultPort ||
            !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.UserInfo)) return false;
        return uri.AbsolutePath.Equals($"/{RepoOwner}/{RepoName}/releases/download/{tag}/{name}", StringComparison.Ordinal);
    }

    private static bool IsSha256(string digest) => digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) &&
        digest.Length == 71 && digest.AsSpan(7).ToString().All(Uri.IsHexDigit);

    public static bool IsSetupAsset(string name, string tag) => !string.IsNullOrWhiteSpace(name) &&
        (name.Equals($"{AssetPrefix}-{tag.Trim()}.exe", StringComparison.OrdinalIgnoreCase) ||
         name.Equals(LegacyAssetName, StringComparison.OrdinalIgnoreCase));

    public static async Task<string?> DownloadAndLaunchAsync(string url, string tag)
    {
        if (!await UpdateLock.WaitAsync(0)) return null;
        string? work = null;
        try
        {
            LastDownloadedPath = null;
            var info = _available;
            // La interfaz no puede elegir un origen o versión distintos de la consulta nativa.
            if (info == null || info.SetupUrl != url || info.Tag != tag || !IsNewer(Current(), info.Version)) return null;
            string? currentExe = Environment.ProcessPath;
            if (currentExe == null || !Path.GetFileName(currentExe).Equals("TempPanel.exe", StringComparison.OrdinalIgnoreCase)) return null;
            work = Path.Combine(Path.GetTempPath(), "TempPanel-Update-" + Guid.NewGuid().ToString("N"));
            // La app puede estar elevada: un directorio temporal heredado del
            // usuario no debe permitir modificar el paquete antes de aplicarlo.
            var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            security.SetOwner(admins);
            const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            security.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            if (Directory.Exists(work)) throw new IOException("El directorio temporal ya existe.");
            new DirectoryInfo(work).Create(security);
            string archive = Path.Combine(work, "update.zip");
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(10));
            using var res = await Http.GetAsync(info.SetupUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!res.IsSuccessStatusCode || res.Content.Headers.ContentLength > MaxDownloadBytes) return null;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var input = await res.Content.ReadAsStreamAsync())
            await using (var output = new FileStream(archive, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                byte[] buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, timeout.Token)) > 0)
                {
                    total += read;
                    if (total > MaxDownloadBytes) throw new InvalidDataException("Paquete demasiado grande.");
                    hash.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), timeout.Token);
                }
            }
            if (!Convert.ToHexString(hash.GetHashAndReset()).Equals(info.Digest[7..], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("El paquete no coincide con el resumen de GitHub.");
            string stage = Path.Combine(work, "stage");
            UpdatePackage.ExtractValidated(archive, stage);
            // Una copia del ejecutable actual actúa como ayudante mientras la app está cerrada.
            string helper = Path.Combine(work, "TempPanel.exe");
            File.Copy(currentExe, helper);
            LastDownloadedPath = work;
            var psi = new ProcessStartInfo(helper) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = work };
            psi.ArgumentList.Add("--apply-update");
            psi.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            psi.ArgumentList.Add(AppContext.BaseDirectory);
            psi.ArgumentList.Add(work);
            if (Process.Start(psi) == null) return null;
            work = null; // el ayudante conserva el paquete y su respaldo
            return archive;
        }
        catch (Exception ex) { AppLogger.Error("Update download: " + ex); return null; }
        finally
        {
            if (work != null) { try { Directory.Delete(work, true); } catch { } }
            UpdateLock.Release();
        }
    }

    public static Task<bool> RetryLaunchAsync() => Task.FromResult(false);
    public static void Unblock(string path) { /* No se modifican marcas de seguridad de archivos. */ }
    public static Version? ParseTag(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        return Version.TryParse(tag.Trim().TrimStart('v', 'V'), out var v) ? v : null;
    }
    public static bool IsNewer(Version current, Version latest) => latest > current;
}
