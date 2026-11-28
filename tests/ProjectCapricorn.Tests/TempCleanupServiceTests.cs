using System.IO;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class TempCleanupServiceTests
{
    [Fact]
    public void Clean_DeletesFilesAndSubdirectories_PreservesRootDirectory()
    {
        string root = Path.Combine(Path.GetTempPath(), $"capri_test_{Guid.NewGuid():N}");
        string subDir = Path.Combine(root, "nested");
        Directory.CreateDirectory(subDir);

        try
        {
            File.WriteAllBytes(Path.Combine(root, "a.tmp"), [1, 2, 3, 4]);
            File.WriteAllBytes(Path.Combine(subDir, "b.tmp"), [5, 6]);

            var result = TempCleanupService.Clean([root]);

            Assert.True(Directory.Exists(root));
            Assert.False(Directory.Exists(subDir));
            Assert.Equal(2, result.DeletedFiles);
            Assert.Equal(1, result.DeletedDirectories);
            Assert.Equal(6, result.FreedBytes);
            Assert.Equal(0, result.SkippedEntries);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void Clean_SkipsLockedFileAndContinues()
    {
        string root = Path.Combine(Path.GetTempPath(), $"capri_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        string lockedFile = Path.Combine(root, "locked.tmp");
        string unlockedFile = Path.Combine(root, "free.tmp");

        try
        {
            File.WriteAllBytes(lockedFile, [1, 2, 3]);
            File.WriteAllBytes(unlockedFile, [4, 5, 6, 7]);

            using var stream = new FileStream(lockedFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            var result = TempCleanupService.Clean([root]);

            Assert.Equal(1, result.DeletedFiles);
            Assert.Equal(4, result.FreedBytes);
            Assert.Equal(1, result.SkippedEntries);
            Assert.False(File.Exists(unlockedFile));
            Assert.True(File.Exists(lockedFile));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}