namespace StorageExplore.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using StorageExplore.Services;

using Xunit;

public sealed class PathBoundaryTests
{
    [Fact]
    public void CaseOnlySiblingUsesPlatformPathRules()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var bucket = directory.CreateSubdirectory("Default");
            var service = CreateService(bucket.FullName);

            var result = service.ResolvePath("test", "../DEFAULT/secret.txt");

            if (OperatingSystem.IsWindows())
            {
                Assert.Equal(Path.GetFullPath(Path.Combine(bucket.FullName, "../DEFAULT/secret.txt")), result);
            }
            else
            {
                Assert.Null(result);
            }
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Theory]
    [InlineData("../Default-Other/secret.txt")]
    [InlineData("../other/secret.txt")]
    [InlineData("../../secret.txt")]
    public void SiblingAndParentPathsAreRejected(string relative)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var bucket = directory.CreateSubdirectory("Default");
            Assert.Null(CreateService(bucket.FullName).ResolvePath("test", relative));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void FileWithinBucketIsAccepted()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var service = CreateService(directory.FullName);
            Assert.Equal(Path.Combine(directory.FullName, "folder", "file.txt"), service.ResolvePath("test", "folder/file.txt"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DirectoryLinksAreRejected(bool broken)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var bucket = directory.CreateSubdirectory("bucket");
            var outside = directory.CreateSubdirectory("outside");
            var link = Path.Combine(bucket.FullName, "link");
            Directory.CreateSymbolicLink(link, outside.FullName);
            if (broken)
            {
                outside.Delete();
            }

            Assert.Null(CreateService(bucket.FullName).ResolvePath("test", "link/secret.txt"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static FileStorageService CreateService(string path) =>
        new(NullLogger<FileStorageService>.Instance, Options.Create(new FileStorageSetting { Buckets = new() { ["test"] = path } }));
}
