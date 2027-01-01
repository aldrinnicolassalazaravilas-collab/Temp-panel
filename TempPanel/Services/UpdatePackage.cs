using System.IO;
using System.IO.Compression;

namespace TempPanel.Services;

/// <summary>Validates the contents of an update archive before any installed file is touched.</summary>
public static class UpdatePackage
{
    private const long MaxExpandedBytes = 600L * 1024 * 1024;
    private const int MaxEntries = 2000;

    public static void ExtractValidated(string archivePath, string destination)
    {
        if (Directory.Exists(destination) && Directory.EnumerateFileSystemEntries(destination).Any())
            throw new InvalidDataException("Update staging directory must be empty.");
        Directory.CreateDirectory(destination);
        string root = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        using var zip = ZipFile.OpenRead(archivePath);
        if (zip.Entries.Count > MaxEntries) throw new InvalidDataException("Too many update files.");
        long total = 0;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool exe = false;
        foreach (var entry in zip.Entries)
        {
            // Nunca se aceptan enlaces simbólicos o reparse points dentro del paquete.
            int unixType = (entry.ExternalAttributes >> 16) & 0xF000;
            if (unixType == 0xA000 || (entry.ExternalAttributes & 0x400) != 0)
                throw new InvalidDataException("Links are not allowed in update packages.");
            string name = entry.FullName.Replace('\\', '/');
            if (name.StartsWith('/') || name.Contains(':') || name.Split('/').Any(p => p is ".." or "."))
                throw new InvalidDataException("Invalid update path.");
            bool directory = name.EndsWith('/');
            if (!directory && !IsManagedFile(name))
                throw new InvalidDataException("Unexpected file in update package.");
            string path = Path.GetFullPath(Path.Combine(root, name.Replace('/', Path.DirectorySeparatorChar)));
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Update path escapes staging directory.");
            if (!names.Add(path)) throw new InvalidDataException("Duplicate update path.");
            if (entry.Length > MaxExpandedBytes - total) throw new InvalidDataException("Update package is too large.");
            total += entry.Length;
            if (name.Equals("TempPanel.exe", StringComparison.OrdinalIgnoreCase)) exe = true;
        }
        if (!exe) throw new InvalidDataException("Update package does not contain TempPanel.exe.");
        zip.ExtractToDirectory(destination);
    }

    private static bool IsManagedFile(string name) =>
        name.Equals("TempPanel.exe", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("temppanel_core.dll", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("Frontend/", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("Tools/", StringComparison.OrdinalIgnoreCase);
}

