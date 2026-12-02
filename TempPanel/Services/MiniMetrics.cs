using System.Globalization;
using TempPanel.Sensors;

namespace TempPanel.Services;

/// <summary>
/// Catálogo de datos que puede mostrar la mini ventana (v3.1.0). Es lógica
/// pura y sin UI para poder probarla: traduce una lectura real a texto y
/// unidad. Un valor ausente siempre queda como "—" (nunca se inventa).
/// </summary>
public sealed record MiniMetricInfo(string Key, string Label, string Caption, string Color);

public static class MiniMetrics
{
    public static readonly MiniMetricInfo[] All =
    {
        new("cpu_temp",    "CPU",       "CPU · temperatura",    "#22D3EE"),
        new("cpu_load",    "CPU carga", "CPU · carga",          "#4F8CFF"),
        new("cpu_power",   "CPU W",     "CPU · potencia",       "#FBBF24"),
        new("gpu_temp",    "GPU",       "GPU · temperatura",    "#F472B6"),
        new("gpu_load",    "GPU carga", "GPU · carga",          "#F472B6"),
        new("fps",         "FPS",       "FPS mostrados",        "#22D3EE"),
        new("ram",         "RAM",       "Memoria · uso",        "#A78BFA"),
        new("battery",     "Batería",   "Batería · nivel",      "#34D399"),
        new("battery_time","Autonomía", "Batería · autonomía",  "#34D399"),
        new("session",     "Sesión",    "CPU · mín–máx sesión", "#22D3EE")
    };

    public static MiniMetricInfo? Find(string? key) =>
        All.FirstOrDefault(m => string.Equals(m.Key, key, StringComparison.OrdinalIgnoreCase));

    public static bool IsTemperature(string? key) =>
        key is "cpu_temp" or "gpu_temp" or "session";

    public static bool IsTime(string? key) => key == "battery_time";

    private static double? ToUnit(double? c, AppConfig cfg) =>
        c.HasValue && cfg.Unit == "F" ? c.Value * 9 / 5 + 32 : c;

    private static string N1(double? v) =>
        v.HasValue ? v.Value.ToString("0.0", CultureInfo.InvariantCulture) : "—";

    /// <summary>Valor sin unidad (la unidad se pinta aparte y más pequeña).</summary>
    public static string Value(string? key, Snapshot s, AppConfig cfg)
    {
        switch ((key ?? "").ToLowerInvariant())
        {
            case "cpu_temp":
                return N1(ToUnit(s.Cpu.PackageTemp, cfg));
            case "cpu_load":
                return N1(s.Cpu.TotalLoad);
            case "cpu_power":
                return N1(s.Cpu.Power);
            case "gpu_temp":
                return N1(ToUnit(s.Gpu.Temp, cfg));
            case "gpu_load":
                return N1(s.Gpu.Load);
            case "fps":
                return s.FrameRate.FramesPerSecond is double fps
                    ? fps.ToString("0", CultureInfo.InvariantCulture) : "—";
            case "ram":
                if (s.Memory.PercentUsed.HasValue) return N1(s.Memory.PercentUsed);
                if (s.Memory.UsedMb.HasValue && s.Memory.TotalMb is > 0)
                    return N1(s.Memory.UsedMb.Value / s.Memory.TotalMb.Value * 100);
                return "—";
            case "battery":
                return s.Battery.Present ? N1(s.Battery.Percent) : "—";
            case "battery_time":
                return MinutesText(s.Battery.RemainingMinutes);
            case "session":
                if (!s.Session.CpuTempMin.HasValue || !s.Session.CpuTempMax.HasValue) return "—";
                double min = ToUnit(s.Session.CpuTempMin, cfg) ?? 0;
                double max = ToUnit(s.Session.CpuTempMax, cfg) ?? 0;
                return min.ToString("0.0", CultureInfo.InvariantCulture) + "–" +
                       max.ToString("0.0", CultureInfo.InvariantCulture);
            default:
                return "—";
        }
    }

    public static string Unit(string? key, AppConfig cfg)
    {
        switch ((key ?? "").ToLowerInvariant())
        {
            case "cpu_temp":
            case "gpu_temp":
            case "session":
                return cfg.Unit == "F" ? "°F" : "°C";
            case "cpu_load":
            case "gpu_load":
            case "ram":
            case "battery":
                return "%";
            case "fps":
                return "FPS";
            case "cpu_power":
                return "W";
            default:
                return "";
        }
    }

    /// <summary>Valor completo para fichas y leyendas ("82.0 °C", "1 h 25 min").</summary>
    public static string FullText(string? key, Snapshot s, AppConfig cfg)
    {
        string v = Value(key, s, cfg);
        string u = Unit(key, cfg);
        return u.Length > 0 && v != "—" ? v + " " + u : v;
    }

    public static string Note(string? key, Snapshot s, AppConfig cfg)
    {
        switch ((key ?? "").ToLowerInvariant())
        {
            case "cpu_temp": return s.Cpu.PackageTempSource ?? "Temperatura del paquete";
            case "cpu_load": return s.Cpu.Throttling ? "Carga total · posible limitación" : "Carga total";
            case "cpu_power": return "Potencia del paquete";
            case "gpu_temp": return s.Gpu.TempSource ?? s.Gpu.Name ?? "Temperatura de GPU";
            case "gpu_load": return s.Gpu.Name ?? "Carga de GPU";
            case "fps": return s.FrameRate.ProcessName is { Length: > 0 } name
                ? "Proceso: " + name : s.FrameRate.Status;
            case "ram":
                return s.Memory.UsedMb.HasValue && s.Memory.TotalMb.HasValue
                    ? $"{s.Memory.UsedMb.Value / 1024.0:0.0} / {s.Memory.TotalMb.Value / 1024.0:0.0} GB"
                    : "Uso de memoria";
            case "battery": return s.Battery.Status;
            case "battery_time": return "Autonomía estimada por Windows";
            case "session": return "Mínimo y máximo de esta sesión";
            default: return "";
        }
    }

    /// <summary>Color del dato. Temperaturas y batería cambian con los umbrales.</summary>
    public static string ColorFor(string? key, Snapshot s, AppConfig cfg)
    {
        string k = (key ?? "").ToLowerInvariant();
        if (k == "cpu_temp" && s.Cpu.PackageTemp is double ct)
        {
            if (ct >= cfg.CpuCritTemp) return "#F87171";
            if (ct >= cfg.CpuWarnTemp) return "#FBBF24";
        }
        if (k == "gpu_temp" && s.Gpu.Temp is double gt)
        {
            if (gt >= cfg.GpuCritTemp) return "#F87171";
            if (gt >= cfg.GpuWarnTemp) return "#FBBF24";
        }
        if (k == "battery" && s.Battery.Present && s.Battery.Percent is double bp)
        {
            if (bp <= 15) return "#F87171";
            if (bp <= 35) return "#FBBF24";
        }
        return Find(k)?.Color ?? "#22D3EE";
    }

    public static string MinutesText(double? minutes)
    {
        if (!minutes.HasValue || minutes.Value < 0) return "—";
        int total = (int)Math.Round(minutes.Value);
        if (total < 60) return $"{total} min";
        return $"{total / 60} h {total % 60:00} min";
    }
}
