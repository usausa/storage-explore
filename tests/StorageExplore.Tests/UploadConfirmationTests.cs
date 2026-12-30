namespace StorageExplore.Tests;

using System.Reflection;

using BlazorComponents;

using Bunit;

using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using StorageExplore.Components.Pages;
using StorageExplore.Services;

using Xunit;

public sealed class UploadConfirmationTests
{
    [Theory]
    [InlineData(false, "", false)]
    [InlineData(true, "", false)]
    [InlineData(false, "current", false)]
    [InlineData(true, "current", false)]
    [InlineData(false, "current", true)]
    [InlineData(true, "current", true)]
    public async Task NestedDuplicateRequiresConfirmation(bool approve, string currentPath, bool differentCase)
    {
        if (differentCase && !OperatingSystem.IsWindows())
        {
            Assert.Skip("Case-insensitive filesystem verification requires Windows.");
        }
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var destination = Path.Combine(directory.FullName, currentPath, "folder", "file.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            await File.WriteAllTextAsync(destination, "original", Xunit.TestContext.Current.CancellationToken).ConfigureAwait(true);
            using var context = CreateContext(directory.FullName);
            var component = context.Render<FileBrowser>(parameters => parameters.AddCascadingValue("Bucket", "test").Add(model => model.Path, currentPath));
            var name = differentCase ? "FOLDER/FILE.TXT" : "folder/file.txt";
            var args = new FileUploadStartingEventArgs([new FileUploadEntry(name, false, 1)], 1, 1);
            var upload = component.FindComponent<FileUpload>();
            await Task.WhenAll(
                component.InvokeAsync(() => upload.Instance.OnStarting.InvokeAsync(args)),
                component.InvokeAsync(async () =>
                {
                    try
                    {
                        component.WaitForAssertion(() => Assert.Contains(name, component.Find(".fb-overwrite-list").TextContent, StringComparison.Ordinal));
                        var selector = approve ? ".fb-modal-footer .btn-se-primary" : ".fb-modal-footer .btn-se-ghost";
                        await component.Find(selector).ClickAsync(new MouseEventArgs()).ConfigureAwait(true);
                    }
                    finally
                    {
                        typeof(FileBrowser).GetMethod("CancelOverwrite", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(component.Instance, null);
                    }
                })).ConfigureAwait(true);
            Assert.Equal(!approve, args.Cancel);
            Assert.Equal("original", await File.ReadAllTextAsync(destination, Xunit.TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public async Task ExistingFolderWithNewChildDoesNotRequireConfirmation()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            directory.CreateSubdirectory("folder");
            using var context = CreateContext(directory.FullName);
            var component = context.Render<FileBrowser>(parameters => parameters.AddCascadingValue("Bucket", "test"));
            var args = new FileUploadStartingEventArgs([new FileUploadEntry("folder", true, 0), new FileUploadEntry("folder/new.txt", false, 1)], 1, 1);
            await component.InvokeAsync(() => component.FindComponent<FileUpload>().Instance.OnStarting.InvokeAsync(args)).ConfigureAwait(true);
            Assert.False(args.Cancel);
            Assert.Empty(component.FindAll(".fb-overwrite-list"));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static BunitContext CreateContext(string path)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddDataProtection().PersistKeysToFileSystem(Directory.CreateDirectory(Path.Combine(path, "keys"))).UseEphemeralDataProtectionProvider();
        context.Services.AddSingleton(new FileStorageService(NullLogger<FileStorageService>.Instance,
            Options.Create(new FileStorageSetting { Buckets = new() { ["test"] = path } })));
        return context;
    }
}
