namespace StorageExplore.Tests;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using StorageExplore.Endpoints;
using StorageExplore.Services;

using Xunit;

public sealed class PreviewTests
{
    [Theory]
    [InlineData("preview", ".html", true)]
    [InlineData("preview", ".svg", true)]
    [InlineData("preview", ".txt", false)]
    [InlineData("preview", ".png", false)]
    [InlineData("preview", ".pdf", false)]
    [InlineData("preview", ".mp4", false)]
    [InlineData("preview", ".mp3", false)]
    [InlineData("thumbnail", ".svg", true)]
    [InlineData("thumbnail", ".png", false)]
    public async Task PreviewResponsesRestrictActiveContent(string route, string extension, bool attachment)
    {
        var token = TestContext.Current.CancellationToken;
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var name = "資料" + extension;
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, name), "contents", token);
            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseTestServer();
            builder.Services.AddDataProtection().PersistKeysToFileSystem(directory.CreateSubdirectory("keys")).UseEphemeralDataProtectionProvider();
            builder.Services.AddAntiforgery();
            builder.Services.AddSingleton(new FileStorageService(NullLogger<FileStorageService>.Instance,
                Options.Create(new FileStorageSetting { Buckets = new() { ["test"] = directory.FullName } })));
            await using var app = builder.Build();
            app.UseAntiforgery();
            app.MapFileEndpoints();
            await app.StartAsync(token);
            using var client = app.GetTestClient();

            using var response = await client.GetAsync(new Uri($"/api/files/{route}/test/{Uri.EscapeDataString(name)}", UriKind.Relative), token);

            response.EnsureSuccessStatusCode();
            Assert.Equal("sandbox", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
            Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
            if (attachment)
            {
                Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
                Assert.Equal(name, response.Content.Headers.ContentDisposition?.FileNameStar);
            }
            else
            {
                Assert.Null(response.Content.Headers.ContentDisposition);
            }
            Assert.Equal("contents", await response.Content.ReadAsStringAsync(token));
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
