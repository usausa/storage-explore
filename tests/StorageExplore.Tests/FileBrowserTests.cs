namespace StorageExplore.Tests;

using Bunit;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using StorageExplore.Components.Pages;
using StorageExplore.Services;

using Xunit;

public sealed class FileBrowserTests
{
    [Fact]
    public void FailedFolderCreationIsDisplayedAndCanBeRetried()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "blocked"), "existing");
            using var context = CreateContext(directory.FullName);
            var component = context.Render<FileBrowser>(p => p.AddCascadingValue("Bucket", "test"));
            component.FindAll("button").Single(static button => button.TextContent.Contains("New folder", StringComparison.Ordinal)).Click();
            component.Find(".fb-new-folder-input").Input("blocked");

            component.Find(".fb-new-folder .btn-se-primary").Click();

            component.WaitForAssertion(() => Assert.Contains("Failed to create folder", component.Find(".fb-error-toast").TextContent, StringComparison.Ordinal));
            component.Find(".fb-new-folder-input").Input("valid");
            component.Find(".fb-new-folder .btn-se-primary").Click();
            component.WaitForAssertion(() => Assert.True(Directory.Exists(Path.Combine(directory.FullName, "valid"))));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void FailedDeletionIsDisplayed()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "locked.txt");
            using var locked = File.Open(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
            using var context = CreateContext(directory.FullName);
            var component = context.Render<FileBrowser>(p => p.AddCascadingValue("Bucket", "test"));
            component.WaitForAssertion(() => Assert.Single(component.FindAll("[title='Delete']")));
            component.Find("[title='Delete']").Click();

            component.Find(".fb-modal-footer .btn-se-primary").Click();

            component.WaitForAssertion(() => Assert.Contains("Failed to delete", component.Find(".fb-error-toast").TextContent, StringComparison.Ordinal));
            Assert.True(File.Exists(path));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void FailedRenameIsDisplayed()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "locked.txt");
            using var locked = File.Open(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
            using var context = CreateContext(directory.FullName);
            var component = context.Render<FileBrowser>(p => p.AddCascadingValue("Bucket", "test"));
            component.WaitForAssertion(() => Assert.Single(component.FindAll("[title='Rename']")));
            component.Find("[title='Rename']").Click();
            component.Find(".fb-rename-input").Input("renamed.txt");

            component.Find(".fb-rename-inline [title='Confirm']").Click();

            component.WaitForAssertion(() => Assert.Contains("Rename failed", component.Find(".fb-error-toast").TextContent, StringComparison.Ordinal));
            Assert.True(File.Exists(path));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void InvalidListingPathIsDisplayed()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            using var context = CreateContext(directory.FullName);
            var component = context.Render<FileBrowser>(p => p.AddCascadingValue("Bucket", "test").Add(x => x.Path, "\0"));
            component.WaitForAssertion(() => Assert.Contains("Failed to load files", component.Find(".fb-error-toast").TextContent, StringComparison.Ordinal));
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
        context.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        context.Services.AddSingleton(new FileStorageService(NullLogger<FileStorageService>.Instance,
            Options.Create(new FileStorageSetting { Buckets = new() { ["test"] = path } })));
        return context;
    }
}
