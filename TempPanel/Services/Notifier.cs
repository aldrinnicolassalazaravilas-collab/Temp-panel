using TempPanel.Sensors;

namespace TempPanel.Services;

/// <summary>
/// Emite el aviso de batería según el modo configurado.
/// IMPORTANTE: notificar no detiene la carga física; ningún método
/// compatible y seguro para este modelo, así que solo se notifica.
/// </summary>
public sealed class Notifier
{
    public const string Title = "TempPanel — Batería al 80 %";

    private readonly Action<string, string, bool> _showPopup;
    private readonly Action<string, string, bool> _showBalloon;
    private readonly Action<double, bool>? _showFullPopup;

    public Notifier(Action<string, string, bool> showPopup, Action<string, string, bool> showBalloon,
        Action<double, bool>? showFullPopup = null)
    {
        _showPopup = showPopup;
        _showBalloon = showBalloon;
        _showFullPopup = showFullPopup;
    }

    public void NotifyBattery(AppConfig cfg, double pct)
    {
        string title = $"TempPanel — Batería al {cfg.BatteryThreshold:0} %";
        string message = $"La batería de tu portátil ha llegado al {cfg.BatteryThreshold:0} %. " +
            "Si no necesitas toda la autonomía, puedes desconectar el cargador para ayudar a reducir el desgaste de la batería.";
        if (cfg.BatteryMode == "balloon") _showBalloon(title, message, cfg.BatterySound);
        else _showPopup(title, message, cfg.BatterySound);
    }

    public void NotifyBatteryTest(AppConfig cfg)
    {
        // Prueba de apariencia: deja claro que NO es un nivel real.
        const string prefix = "[PRUEBA] Así se verá el aviso. No significa que la batería haya llegado al umbral. ";
        string title = "TempPanel — Prueba de notificación";
        string message = prefix + "La batería de tu portátil ha llegado al 80 %. Si no necesitas toda la autonomía, " +
            "puedes desconectar el cargador para ayudar a reducir el desgaste de la batería.";
        if (cfg.BatteryMode == "balloon") _showBalloon(title, message, cfg.BatterySound);
        else _showPopup(title, message, cfg.BatterySound);
    }

    public void NotifyFull(AppConfig cfg, double pct)
    {
        string title = "TempPanel — Batería cargada";
        string message = $"La batería está al {pct:0} %. Puedes desconectar el cargador si no la necesitas al máximo.";
        if (cfg.BatteryMode == "balloon") _showBalloon(title, message, cfg.BatterySound);
        else if (_showFullPopup != null) _showFullPopup(pct, cfg.BatterySound);
        else _showPopup(title, message, cfg.BatterySound);
    }

    /// <summary>v3.1.0 — el cargador se acaba de desconectar.</summary>
    public void NotifyUnplugged(AppConfig cfg, double pct, double? minutes)
    {
        string title = "TempPanel — Cargador desconectado";
        string message = $"El portátil está usando la batería ({pct:0.0} %)." +
            (minutes.HasValue ? $" Autonomía estimada: {MinutesText(minutes)}." : "") +
            " Conecta el cargador si quieres mantener la carga.";
        if (cfg.BatteryMode == "balloon") _showBalloon(title, message, cfg.BatterySound);
        else _showPopup(title, message, cfg.BatterySound);
    }

    /// <summary>v3.1.0 — nivel bajo mientras se usa la batería.</summary>
    public void NotifyLowBattery(AppConfig cfg, double pct, double? minutes, bool unplugged)
    {
        string title = $"TempPanel — Batería baja ({pct:0} %)";
        string message = (unplugged ? "El cargador está desconectado. " : "") +
            $"Queda un {pct:0.0} % de batería." +
            (minutes.HasValue ? $" Autonomía estimada: {MinutesText(minutes)}." : "") +
            " Conecta el cargador.";
        if (cfg.BatteryMode == "balloon") _showBalloon(title, message, cfg.BatterySound);
        else _showPopup(title, message, cfg.BatterySound);
    }

    private static string MinutesText(double? minutes)
    {
        if (!minutes.HasValue || minutes.Value < 0) return "—";
        int total = (int)Math.Round(minutes.Value);
        return total < 60 ? $"{total} min" : $"{total / 60} h {total % 60:00} min";
    }
}
