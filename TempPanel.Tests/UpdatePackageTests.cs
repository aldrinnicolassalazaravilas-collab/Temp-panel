using System.IO;
using System.IO.Compression;
using TempPanel.Services;
using Xunit;

namespace TempPanel.Tests;

public sealed class UpdatePackageTests
{
    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("folder/../../outside.txt")]
    [InlineData("C:/outside.txt")]
    public void RejectsPathsOutsideStaging(string name)
    {
        string root = Path.Combine(Path.GetTempPath(), "temppanel-update-test-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        try
        {
            string archive = Path.Combine(root, "update.zip");
            using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            {
                zip.CreateEntry("TempPanel.exe");
                zip.CreateEntry(name);
            }
            Assert.Throws<InvalidDataException>(() => UpdatePackage.ExtractValidated(archive, Path.Combine(root, "staging")));
            Assert.False(File.Exists(Path.Combine(root, "outside.txt")));
        }
        finally { Directory.Delete(root, true); }
    }
}
