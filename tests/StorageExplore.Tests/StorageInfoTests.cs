namespace StorageExplore.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using StorageExplore.Services;

using Xunit;

public sealed class StorageInfoTests
{
    [Fact]
    public void UnknownBucketReturnsZero()
    {
        var service = CreateService(Path.GetTempPath());
        Assert.Equal((0L, 0L), service.GetStorageInfo("missing"));
    }

    [Fact]
    public void NormalBucketReportsItsVolume()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var expected = new DriveInfo(directory.FullName);
            var (totalBytes, freeBytes) = CreateService(directory.FullName).GetStorageInfo("test");
            Assert.Equal(expected.TotalSize, totalBytes);
            Assert.InRange(freeBytes, 0, totalBytes);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void LinuxBucketUsesItsSeparateMount()
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Skip("Linux mount verification requires Linux.");
        }
        const string mount = "/dev/shm";
        if (!Directory.Exists(mount))
        {
            Assert.Skip("/dev/shm is not mounted.");
        }
        var expected = new DriveInfo(mount);
        if (expected.TotalSize == new DriveInfo("/").TotalSize)
        {
            Assert.Skip("A mount with a different capacity is required.");
        }
        var path = Path.Combine(mount, $"storage-test-{Guid.NewGuid():N}");
        var directory = Directory.CreateDirectory(path);
        try
        {
            Assert.Equal(expected.TotalSize, CreateService(directory.FullName).GetStorageInfo("test").TotalBytes);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static FileStorageService CreateService(string path) =>
        new(NullLogger<FileStorageService>.Instance, Options.Create(new FileStorageSetting { Buckets = new() { ["test"] = path } }));
}
