using System.Diagnostics;
using System.IO;
using TempPanel.Sensors;

namespace TempPanel.Services;

/// <summary>Relevo externo: espera al proceso anterior y restaura archivos si falla una copia.</summary>
public static class UpdateApplier
{
    public static void Apply(string[] args)
    {
        if (args.Length != 4 || !int.TryParse(args[1], out int pid)) return;
        string install = Path.GetFullPath(args[2]);
        string work = Path.GetFullPath(args[3]);
        string stage = Path.Combine(work, "stage");
        string backup = Path.Combine(work, "backup");
        string exe = Path.Combine(install, "TempPanel.exe");
        var changed = new List<(string Destination, string? Backup)>();
        bool lockHeld = false;
        using var mutex = new Mutex(false, "TempPanelSingleInstance");
        try
        {
            if (!File.Exists(exe) || !File.Exists(Path.Combine(stage, "TempPanel.exe"))) return;
            try
            {
                using var parent = Process.GetProcessById(pid);
                if (!parent.WaitForExit(60000)) throw new IOException("La aplicación no se cerró a tiempo.");
            }
            catch (ArgumentException) { /* ya terminó */ }
            try { lockHeld = mutex.WaitOne(TimeSpan.FromSeconds(30)); }
            catch (AbandonedMutexException) { lockHeld = true; }
            if (!lockHeld) throw new IOException("Otra instancia está usando TempPanel.");
            Directory.CreateDirectory(backup);
            foreach (string source in Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(stage, source);
                string destination = Path.Combine(install, relative);
                string? prior = null;
                EnsureNoReparsePoints(install, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                if (File.Exists(destination))
                {
                    prior = Path.Combine(backup, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(prior)!);
                    File.Copy(destination, prior, false);
                }
                // Registrar primero para restaurar incluso si la copia queda incompleta.
                changed.Add((destination, prior));
                File.Copy(source, destination, true);
            }
            AppLogger.Info("Actualización aplicada; respaldo: " + backup);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Update apply: " + ex);
            foreach (var item in changed.AsEnumerable().Reverse())
            {
                try
                {
                    if (item.Backup != null) File.Copy(item.Backup, item.Destination, true);
                    else if (File.Exists(item.Destination)) File.Delete(item.Destination);
                }
                catch (Exception rollback) { AppLogger.Error("Update rollback: " + rollback); }
            }
        }
        finally
        {
            if (lockHeld)
            {
                mutex.ReleaseMutex();
                try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = install }); }
                catch (Exception ex) { AppLogger.Error("Update restart: " + ex); }
            }
        }
    }

    private static void EnsureNoReparsePoints(string root, string relative)
    {
        string current = root;
        if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("La carpeta de instalación es un enlace.");
        foreach (string part in relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            current = Path.Combine(current, part);
            if ((File.Exists(current) || Directory.Exists(current)) &&
                (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("La actualización encontró un enlace en el destino.");
        }
    }
}
