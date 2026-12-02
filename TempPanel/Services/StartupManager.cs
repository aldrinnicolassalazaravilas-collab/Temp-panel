using System.Diagnostics;
using Microsoft.Win32;

namespace TempPanel.Services;

/// <summary>
/// Inicio por usuario en la clave Run de HKCU. No crea tareas elevadas ni
/// bloquea el hilo de interfaz al iniciar o cambiar la preferencia.
/// </summary>
public static class StartupManager
{
    public const string TaskName = "TempPanel";
    private const string ValueName = "TempPanel";
    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    public static string BuildRunValue(string exe) => "\"" + exe + "\"";

    public static string BuildDeleteArgs() => $"/Delete /TN \"{TaskName}\" /F";

    private static string ExePath() =>
        System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TempPanel.exe");

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
            return key?.GetValue(ValueName) is string value && value.Length > 0;
        }
        catch { return false; }
    }

    public static bool Apply(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (key == null) return false;
            if (enable)
                key.SetValue(ValueName, BuildRunValue(ExePath()), RegistryValueKind.String);
            else if (key.GetValue(ValueName) != null)
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            key.Flush();
        }
        catch (Exception ex)
        {
            Sensors.AppLogger.Error("StartupManager Run key: " + ex.Message);
            return false;
        }

        // Quita la tarea HIGHEST que usaban versiones anteriores. La limpieza
        // queda fuera del hilo de UI y no afecta la entrada Run recién guardada.
        _ = Task.Run(RemoveLegacyTask);
        return true;
    }

    private static void RemoveLegacyTask()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("schtasks", BuildDeleteArgs())
            {
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (process == null || process.WaitForExit(5000)) return;
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }
        catch (Exception ex) { Sensors.AppLogger.Info("StartupManager legacy task cleanup: " + ex.Message); }
    }
}
