using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using TempPanel.Sensors;

namespace TempPanel.Services;

public sealed record FpsReading(double? FramesPerSecond, string? ProcessName, string Status);

/// <summary>
/// Reads displayed frame events from the bundled PresentMon console tool.
/// A missing or blocked ETW source stays unavailable; it is never estimated.
/// </summary>
public sealed class FpsCounter : IDisposable
{
    private const double WindowMs = 1000;
    private static readonly TimeSpan FreshFor = TimeSpan.FromSeconds(2.5);
    private readonly object _gate = new();
    private readonly Dictionary<(int ProcessId, string SwapChain), FrameStream> _streams = new();
    private readonly Queue<string> _stderr = new();
    private RustFpsCore? _rustCore;
    private Process? _process;
    private bool _started;
    private bool _disposed;
    private bool _stderrClosed;
    private bool _hasExited;
    private bool _exitHandled;
    private int _exitCode;
    private int _processIdColumn = -1;
    private int _applicationColumn = -1;
    private int _swapChainColumn = -1;
    private int _timestampColumn = -1;
    private string? _failure;

    public FpsCounter()
    {
        try { _rustCore = RustFpsCore.TryCreate(Environment.ProcessId); }
        catch (Exception ex) { AppLogger.Error("Rust FPS core: " + ex.Message); }
    }

    private sealed class FrameStream
    {
        public string ProcessName { get; init; } = "";
        public Queue<double> TimesMs { get; } = new();
        public double LatestTimeMs { get; set; }
        public DateTime LastArrivalUtc { get; set; }
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_started || _disposed) return;
            _started = true;
        }

        string exe = Path.Combine(AppContext.BaseDirectory, "Tools", "PresentMon-2.6.0-x64.exe");
        if (!File.Exists(exe))
        {
            SetFailure("No se encontró PresentMon para medir FPS.");
            return;
        }

        var start = new ProcessStartInfo
        {
            FileName = exe,
            WorkingDirectory = Path.GetDirectoryName(exe)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false)
        };
        start.ArgumentList.Add("--output_stdout");
        start.ArgumentList.Add("--no_console_stats");
        start.ArgumentList.Add("--qpc_time_ms");
        start.ArgumentList.Add("--v2_metrics");
        start.ArgumentList.Add("--exclude_dropped");
        start.ArgumentList.Add("--no_track_gpu");
        start.ArgumentList.Add("--no_track_input");
        start.ArgumentList.Add("--session_name");
        start.ArgumentList.Add($"TempPanelFPS_{Environment.ProcessId}_{Guid.NewGuid():N}");

        var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) => { if (e.Data != null) OnOutput(e.Data); };
        process.ErrorDataReceived += (_, e) => OnError(e.Data);
        process.Exited += (_, _) => OnExited(process);
        lock (_gate)
        {
            if (_disposed) { process.Dispose(); return; }
            _process = process;
        }

        try
        {
            if (!process.Start())
            {
                SetFailure("No se pudo iniciar PresentMon.");
                return;
            }
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }
        catch (Exception ex)
        {
            SetFailure("No se pudo iniciar PresentMon.");
            AppLogger.Error("FpsCounter: " + ex.Message);
        }
    }

    public FpsReading Read()
    {
        lock (_gate)
        {
            if (_disposed) return new(null, null, "Contador de FPS detenido.");
            if (_failure != null) return new(null, null, _failure);
            if (_rustCore != null)
            {
                try { return _rustCore.Read(GetForegroundProcessId(), DateTime.UtcNow.Ticks); }
                catch (Exception ex)
                {
                    _failure = "El núcleo FPS no pudo leer los datos de PresentMon.";
                    AppLogger.Error("Rust FPS core read: " + ex);
                    return new(null, null, _failure);
                }
            }

            DateTime now = DateTime.UtcNow;
            var active = _streams
                .Where(x => now - x.Value.LastArrivalUtc <= FreshFor && x.Value.TimesMs.Count > 0)
                .ToList();
            if (active.Count == 0)
                return new(null, null, "Esperando frames de una aplicación gráfica.");

            int foreground = GetForegroundProcessId();
            var selected = active
                .Where(x => x.Key.ProcessId == foreground)
                .OrderByDescending(x => x.Value.TimesMs.Count)
                .ThenByDescending(x => x.Value.LastArrivalUtc)
                .FirstOrDefault();
            if (selected.Value == null)
                selected = active.OrderByDescending(x => x.Value.TimesMs.Count)
                    .ThenByDescending(x => x.Value.LastArrivalUtc).First();

            return new((double)selected.Value.TimesMs.Count, selected.Value.ProcessName,
                "Frames mostrados en el último segundo.");
        }
    }

    private void OnOutput(string line)
    {
        lock (_gate)
        {
            if (_disposed || _failure != null) return;
            if (_rustCore != null)
            {
                try
                {
                    _rustCore.Feed(line, DateTime.UtcNow.Ticks);
                    return;
                }
                catch (Exception ex)
                {
                    _failure = "El núcleo FPS no pudo procesar los datos de PresentMon.";
                    AppLogger.Error("Rust FPS core feed: " + ex);
                    return;
                }
            }
        }

        var columns = ParseCsv(line);
        lock (_gate)
        {
            if (_disposed || _failure != null) return;
            if (_processIdColumn < 0)
            {
                int processId = Column(columns, "ProcessID");
                int application = Column(columns, "Application");
                int timestamp = Column(columns, "CPUStartQPCTime");
                if (timestamp < 0) timestamp = Column(columns, "CPUStartQPCTimeInMs");
                if (processId >= 0 && application >= 0 && timestamp >= 0)
                {
                    _processIdColumn = processId;
                    _applicationColumn = application;
                    _swapChainColumn = Column(columns, "SwapChainAddress");
                    _timestampColumn = timestamp;
                }
                return;
            }

            int maxColumn = Math.Max(_timestampColumn, Math.Max(_processIdColumn,
                Math.Max(_applicationColumn, _swapChainColumn)));
            if (columns.Count <= maxColumn ||
                !int.TryParse(columns[_processIdColumn], NumberStyles.Integer, CultureInfo.InvariantCulture, out int pid) ||
                !double.TryParse(columns[_timestampColumn], NumberStyles.Float, CultureInfo.InvariantCulture, out double timeMs) ||
                pid <= 0 || !double.IsFinite(timeMs) || pid == Environment.ProcessId)
                return;

            string applicationName = Path.GetFileName(columns[_applicationColumn].Trim());
            if (applicationName.Length == 0 || IsSystemProcess(applicationName)) return;
            string swapChain = _swapChainColumn >= 0 ? columns[_swapChainColumn].Trim() : "";
            var key = (pid, swapChain);
            if (!_streams.TryGetValue(key, out var stream))
            {
                stream = new FrameStream { ProcessName = Path.GetFileNameWithoutExtension(applicationName) };
                _streams[key] = stream;
            }

            stream.LatestTimeMs = Math.Max(stream.LatestTimeMs, timeMs);
            if (timeMs < stream.LatestTimeMs - WindowMs) return;
            stream.TimesMs.Enqueue(timeMs);
            while (stream.TimesMs.Count > 0 && stream.TimesMs.Peek() < stream.LatestTimeMs - WindowMs)
                stream.TimesMs.Dequeue();
            stream.LastArrivalUtc = DateTime.UtcNow;

            if (_streams.Count > 128)
            {
                DateTime cutoff = DateTime.UtcNow - TimeSpan.FromSeconds(10);
                foreach (var stale in _streams.Where(x => x.Value.LastArrivalUtc < cutoff).Select(x => x.Key).ToArray())
                    _streams.Remove(stale);
            }
        }
    }

    private void OnError(string? line)
    {
        lock (_gate)
        {
            if (_disposed) return;
            if (line == null)
            {
                _stderrClosed = true;
            }
            else
            {
                _stderr.Enqueue(line.Trim());
                while (_stderr.Count > 6) _stderr.Dequeue();
            }
        }
        CompleteExitIfReady();
    }

    private void OnExited(Process process)
    {
        int exitCode;
        try { exitCode = process.ExitCode; } catch { exitCode = -1; }
        lock (_gate)
        {
            if (_disposed) return;
            _exitCode = exitCode;
            _hasExited = true;
        }
        CompleteExitIfReady();
    }

    private void CompleteExitIfReady()
    {
        int exitCode;
        string details;
        lock (_gate)
        {
            if (_disposed || !_hasExited || !_stderrClosed || _exitHandled) return;
            _exitHandled = true;
            exitCode = _exitCode;
            details = string.Join(" ", _stderr).ToLowerInvariant();
        }

        string message = details.Contains("access denied") || details.Contains("requires elevated privilege") ||
                         details.Contains("performance log users")
            ? "Windows exige permisos de administrador o pertenecer a Performance Log Users para capturar FPS."
            : "PresentMon se cerró y el contador de FPS no está disponible.";
        SetFailure(message);
        AppLogger.Error($"PresentMon finalizó con código {exitCode}: {details}");
    }

    private void SetFailure(string message)
    {
        lock (_gate)
        {
            if (_disposed) return;
            _failure = message;
        }
    }

    private static int Column(IReadOnlyList<string> columns, string name)
    {
        for (int i = 0; i < columns.Count; i++)
            if (string.Equals(columns[i].Trim(), name, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    private static List<string> ParseCsv(string line)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else quoted = !quoted;
            }
            else if (c == ',' && !quoted)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else field.Append(c);
        }
        fields.Add(field.ToString());
        return fields;
    }

    private static bool IsSystemProcess(string name) => name.Equals("dwm.exe", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("msedgewebview2.exe", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("StartMenuExperienceHost.exe", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("ShellExperienceHost.exe", StringComparison.OrdinalIgnoreCase);

    private static int GetForegroundProcessId()
    {
        try
        {
            IntPtr window = GetForegroundWindow();
            if (window == IntPtr.Zero) return 0;
            GetWindowThreadProcessId(window, out uint processId);
            return processId <= int.MaxValue ? (int)processId : 0;
        }
        catch { return 0; }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    public void Dispose()
    {
        Process? process;
        RustFpsCore? rustCore;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            process = _process;
            _process = null;
            rustCore = _rustCore;
            _rustCore = null;
        }
        try { rustCore?.Dispose(); }
        catch (Exception ex) { AppLogger.Error("Rust FPS core close: " + ex.Message); }
        try
        {
            if (process != null && !process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) { AppLogger.Error("FpsCounter al cerrar: " + ex.Message); }
        finally { process?.Dispose(); }
    }
}
