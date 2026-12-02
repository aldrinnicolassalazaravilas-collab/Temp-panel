using TempPanel.Sensors;

namespace TempPanel.Services;

/// <summary>
/// v3.1.0 — Avisos de alimentación: cargador desconectado y batería baja.
/// Es lógica pura (sin UI), con estado para no repetir el mismo aviso:
///   · "Desconectado" solo al pasar de cargando a descargando.
///   · "Batería baja" una vez al cruzar el umbral; se rearma al cargar o al
///     subir por encima del umbral + 5 % (histéresis).
/// Si el firmware no publica el estado de carga (null), no se avisa: antes
/// callar que inventar. El primer estado observado es la línea base y no
/// dispara "desconectado".
/// </summary>
public sealed class DischargeAlertService
{
    public readonly record struct Result(bool Unplugged, bool LowBattery);

    private readonly object _lock = new();
    private bool _enabled = true;
    private bool _unplugEnabled = true;
    private bool _lowEnabled = true;
    private double _lowPct = 20;
    private bool _seen;
    private bool? _lastCharging;
    private bool _lowNotified;

    public void ApplyOptions(bool enabled, bool unplugEnabled, bool lowEnabled, double lowPct)
    {
        lock (_lock)
        {
            _enabled = enabled;
            _unplugEnabled = unplugEnabled;
            _lowEnabled = lowEnabled;
            _lowPct = Math.Clamp(lowPct, 5, 40);
        }
    }

    /// <summary>
    /// Evalúa una lectura real. <paramref name="charging"/> debe ser null si el
    /// equipo no expone el estado; en ese caso no se dispara nada.
    /// </summary>
    public Result Evaluate(bool present, double? percent, bool? charging)
    {
        lock (_lock)
        {
            if (!present || charging is not bool isCharging ||
                percent is not double pct || pct < 0 || pct > 100)
            {
                return default;
            }

            bool unplugged = false;
            bool low = false;

            if (!_seen)
            {
                // Línea base: si ya estaba descargando (y quizá bajo), no se
                // avisa al abrir la app. Solo se avisa de transiciones.
                _seen = true;
                _lowNotified = !isCharging && pct <= _lowPct;
            }
            else
            {
                if (_enabled && _unplugEnabled && _lastCharging == true && !isCharging)
                    unplugged = true;

                if (isCharging)
                {
                    // Al cargar se rearma el aviso de batería baja: si se vuelve
                    // a desconectar el cargador, el nivel vuelve a importar.
                    _lowNotified = false;
                }
                else if (_enabled && _lowEnabled && pct <= _lowPct)
                {
                    if (!_lowNotified) { _lowNotified = true; low = true; }
                }
                else if (pct > _lowPct + 5)
                {
                    _lowNotified = false;
                }
            }

            _lastCharging = isCharging;
            return new Result(unplugged, low);
        }
    }
}
