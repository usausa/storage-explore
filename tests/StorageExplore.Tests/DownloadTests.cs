namespace StorageExplore.Tests;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using StorageExplore.Endpoints;
using StorageExplore.Services;

using Xunit;

public sealed class DownloadTests
{
    [Fact]
    public async Task DownloadEncodesUnicodeFileName()
    {
        const string name = "資料 1.txt";
        var token = TestContext.Current.CancellationToken;
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, name), "contents", token);
            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseTestServer();
            builder.Services.AddDataProtection().PersistKeysToFileSystem(directory.CreateSubdirectory("keys")).UseEphemeralDataProtectionProvider();
            builder.Services.AddAntiforgery();
            builder.Services.AddSingleton(FileStorageServiceFactory(directory.FullName));
            await using var app = builder.Build();
            app.UseAntiforgery();
            app.MapFileEndpoints();
            await app.StartAsync(token);
            using var client = app.GetTestClient();
            using var response = await client.GetAsync(new Uri("/api/files/download/test/" + Uri.EscapeDataString(name), UriKind.Relative), token);
            response.EnsureSuccessStatusCode();
            Assert.Equal(name, response.Content.Headers.ContentDisposition?.FileNameStar);
            Assert.Equal("contents", await response.Content.ReadAsStringAsync(token));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static FileStorageService FileStorageServiceFactory(string path) =>
        new(Microsoft.Extensions.Logging.Abstractions.NullLogger<FileStorageService>.Instance,
            Microsoft.Extensions.Options.Options.Create(new FileStorageSetting { Buckets = new() { ["test"] = path } }));
}
