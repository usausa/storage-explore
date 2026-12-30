namespace StorageExplore.Components.Pages;

using BlazorComponents;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.WebUtilities;

using StorageExplore.Application;
using StorageExplore.Models;
using StorageExplore.Services;

public partial class FileBrowser
{
    //--------------------------------------------------------------------------------
    // State
    //--------------------------------------------------------------------------------

    private List<FileItem> items = [];
    private FileItem? selectedItem;
    private FileItem? previewItem;
    private bool isLoading;
    private string? operationError;
    private ViewMode viewMode = ViewMode.List;
    private SortField sortField = SortField.Name;
    private bool sortDescending;

    // Upload state
    private FileUpload upload = default!;
    private bool isUploading;
    private int uploadedCount;
    private int uploadTotalCount;
    private long uploadedBytes;
    private long uploadTotalBytes;
    private string uploadCurrentFile = string.Empty;
    private string? uploadError;

    // New folder state
    private bool showNewFolder;
    private string newFolderName = string.Empty;
    private ElementReference newFolderInputRef;
    private bool focusNewFolderInput;

    // Delete state
    private bool showDeleteConfirm;

    // Rename state
    private FileItem? renamingItem;
    private string renameValue = string.Empty;
    private string? renameError;

    // Context menu state
    private bool showContextMenu;
    private double contextMenuX;
    private double contextMenuY;
    private FileItem? contextMenuItem;

    // Overwrite confirmation state
    private bool showOverwriteConfirm;
    private List<string> overwriteFileNames = [];
    private TaskCompletionSource<bool>? overwriteTcs;

    private string previousBucket = string.Empty;
    private bool isInitialized;

    //--------------------------------------------------------------------------------
    // Parameter
    //--------------------------------------------------------------------------------

    [Parameter]
    public string? Path { get; set; }

    [CascadingParameter(Name = "Bucket")]
    public string Bucket { get; set; } = string.Empty;

    [Inject]
    public FileStorageService Storage { get; set; } = default!;

    [Inject]
    public NavigationManager Navigation { get; set; } = default!;

    //--------------------------------------------------------------------------------
    // Lifecycle
    //--------------------------------------------------------------------------------

    protected override Task OnParametersSetAsync()
    {
        if (!isInitialized)
        {
            previousBucket = Bucket;
            isInitialized = true;
        }
        else if (previousBucket != Bucket)
        {
            previousBucket = Bucket;
            Path = null;
        }

        return LoadItems();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (focusNewFolderInput)
        {
            focusNewFolderInput = false;
            await newFolderInputRef.FocusAsync();
        }
    }

    //--------------------------------------------------------------------------------
    // Load
    //--------------------------------------------------------------------------------

    private async Task LoadItems()
    {
        isLoading = true;
        operationError = null;
        selectedItem = null;
        try
        {
            var bucket = Bucket;
            var path = Path ?? string.Empty;
            items = await Task.Run(() => Storage.GetItems(bucket, path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            items = [];
            operationError = $"Failed to load files: {ex.Message}";
        }
        finally
        {
            isLoading = false;
        }
    }

    //--------------------------------------------------------------------------------
    // Navigation
    //--------------------------------------------------------------------------------

    private void NavigateTo(string path)
    {
        selectedItem = null;
        previewItem = null;
        Navigation.NavigateTo(String.IsNullOrEmpty(path) ? "/" : $"/browse/{path}");
    }

    private void NavigateUp()
    {
        if (String.IsNullOrEmpty(Path))
        {
            return;
        }

        var lastSlash = Path.LastIndexOf('/', StringComparison.Ordinal);
        var parentPath = lastSlash > 0 ? Path[..lastSlash] : string.Empty;
        NavigateTo(parentPath);
    }

    //--------------------------------------------------------------------------------
    // Selection & Preview
    //--------------------------------------------------------------------------------

    private void SelectItem(FileItem item)
    {
        if (item.IsPreviewable())
        {
            selectedItem = item;
            previewItem = item;
        }
        else
        {
            selectedItem = selectedItem == item ? null : item;
        }
    }

    private void OpenItem(FileItem item)
    {
        if (item.IsPreviewable())
        {
            previewItem = item;
        }
        else
        {
            Navigation.NavigateTo(ApiRoutes.Download(Bucket, item.RelativePath), forceLoad: true);
        }
    }

    private void ClosePreview()
    {
        previewItem = null;
    }

    //--------------------------------------------------------------------------------
    // New folder
    //--------------------------------------------------------------------------------

    private void ShowNewFolderDialog()
    {
        newFolderName = string.Empty;
        showNewFolder = true;
        focusNewFolderInput = true;
    }

    private async Task CreateFolder()
    {
        if (String.IsNullOrWhiteSpace(newFolderName))
        {
            return;
        }

        operationError = null;
        try
        {
            var folderPath = String.IsNullOrEmpty(Path) ? newFolderName : $"{Path}/{newFolderName}";
            Storage.CreateDirectory(Bucket, folderPath);
            showNewFolder = false;
            newFolderName = string.Empty;
            await LoadItems();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            operationError = $"Failed to create folder: {ex.Message}";
        }
    }

    private Task OnNewFolderKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Enter")
        {
            return CreateFolder();
        }
        if (e.Key == "Escape")
        {
            showNewFolder = false;
        }
        return Task.CompletedTask;
    }

    //--------------------------------------------------------------------------------
    // Delete
    //--------------------------------------------------------------------------------

    private void DeleteItem(FileItem item)
    {
        selectedItem = item;
        showDeleteConfirm = true;
    }

    private void DeleteSelected()
    {
        if (selectedItem is null)
        {
            return;
        }
        showDeleteConfirm = true;
    }

    private async Task ConfirmDelete()
    {
        if (selectedItem is null)
        {
            return;
        }

        operationError = null;
        try
        {
            Storage.Delete(Bucket, selectedItem.RelativePath, recursive: true);
            showDeleteConfirm = false;
            selectedItem = null;
            await LoadItems();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            showDeleteConfirm = false;
            operationError = $"Failed to delete: {ex.Message}";
        }
    }

    //--------------------------------------------------------------------------------
    // Rename
    //--------------------------------------------------------------------------------

    private void StartRename(FileItem item)
    {
        renamingItem = item;
        renameValue = item.Name;
        renameError = null;
    }

    private async Task ConfirmRename()
    {
        if ((renamingItem is null) || String.IsNullOrWhiteSpace(renameValue))
        {
            return;
        }

        if (renameValue == renamingItem.Name)
        {
            CancelRename();
            return;
        }

        renameError = null;
        try
        {
            var newPath = Storage.Rename(Bucket, renamingItem.RelativePath, renameValue.Trim());
            if (newPath is null)
            {
                renameError = "Rename failed. Name may already exist or contain invalid characters.";
                return;
            }

            renamingItem = null;
            renameValue = string.Empty;
            await LoadItems();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            renameError = $"Rename failed: {ex.Message}";
        }
    }

    private void CancelRename()
    {
        renamingItem = null;
        renameValue = string.Empty;
        renameError = null;
    }

    private Task OnRenameKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Enter")
        {
            return ConfirmRename();
        }
        if (e.Key == "Escape")
        {
            CancelRename();
        }
        return Task.CompletedTask;
    }

    //--------------------------------------------------------------------------------
    // Context menu
    //--------------------------------------------------------------------------------

    private void OnContextMenu(MouseEventArgs e, FileItem item)
    {
        contextMenuItem = item;
        selectedItem = item;
        contextMenuX = e.ClientX;
        contextMenuY = e.ClientY;
        showContextMenu = true;
    }

    private void CloseContextMenu()
    {
        showContextMenu = false;
        contextMenuItem = null;
    }

    private void ContextMenuOpen()
    {
        if (contextMenuItem is null)
        {
            return;
        }
        var item = contextMenuItem;
        CloseContextMenu();

        if (item.IsDirectory)
        {
            NavigateTo(item.RelativePath);
        }
        else
        {
            OpenItem(item);
        }
    }

    private void ContextMenuRename()
    {
        if (contextMenuItem is null)
        {
            return;
        }
        var item = contextMenuItem;
        CloseContextMenu();
        StartRename(item);
    }

    private void ContextMenuDelete()
    {
        if (contextMenuItem is null)
        {
            return;
        }
        selectedItem = contextMenuItem;
        CloseContextMenu();
        showDeleteConfirm = true;
    }

    //--------------------------------------------------------------------------------
    // Upload
    //--------------------------------------------------------------------------------

    private Task ShowUploadDialog() => upload.OpenFilePickerAsync();

    private Task ShowUploadFolderDialog() => upload.OpenFolderPickerAsync();

    private Task CancelUpload() => upload.CancelAsync();

    private async Task OnUploadStarting(FileUploadStartingEventArgs e)
    {
        if (!await CheckDuplicates(e.Entries))
        {
            e.Cancel = true;
            return;
        }

        uploadedCount = 0;
        uploadTotalCount = e.FileCount;
        uploadedBytes = 0;
        uploadTotalBytes = e.TotalBytes;
        uploadCurrentFile = string.Empty;
        uploadError = null;
    }

    private void OnUploadProgress(FileUploadProgress e)
    {
        uploadedCount = e.CompletedFiles;
        uploadTotalCount = e.TotalFiles;
        uploadedBytes = e.LoadedBytes;
        uploadTotalBytes = e.TotalBytes;
        uploadCurrentFile = e.CurrentPath ?? string.Empty;
    }

    private Task OnUploadCompleted(FileUploadResult e)
    {
        if (e.Failed > 0)
        {
            var error = e.Errors[0];
            var reason = error.Status == 0 ? "Network error" : ReasonPhrases.GetReasonPhrase(error.Status);
            uploadError = e.Failed == 1
                ? $"Upload failed for {error.Path}: {reason}"
                : $"Upload failed for {e.Failed} files ({error.Path}: {reason})";
        }

        return LoadItems();
    }

    //--------------------------------------------------------------------------------
    // Overwrite confirmation
    //--------------------------------------------------------------------------------

    private async Task<bool> CheckDuplicates(IEnumerable<FileUploadEntry> entries)
    {
        var duplicates = entries
            .Where(entry => !entry.IsFolder)
            .Where(entry => Storage.GetFileInfo(Bucket, String.IsNullOrEmpty(Path) ? entry.Name : $"{Path}/{entry.Name}") is not null)
            .Select(entry => entry.Name)
            .ToList();
        if (duplicates.Count == 0)
        {
            return true;
        }

        overwriteFileNames = duplicates;
        showOverwriteConfirm = true;
        overwriteTcs = new TaskCompletionSource<bool>();
        StateHasChanged();

        return await overwriteTcs.Task;
    }

    private void ConfirmOverwrite()
    {
        showOverwriteConfirm = false;
        overwriteTcs?.TrySetResult(true);
    }

    private void CancelOverwrite()
    {
        showOverwriteConfirm = false;
        overwriteTcs?.TrySetResult(false);
    }

    //--------------------------------------------------------------------------------
    // Data
    //--------------------------------------------------------------------------------

    private List<Breadcrumb> GetBreadcrumbs()
    {
        if (String.IsNullOrEmpty(Path))
        {
            return [];
        }

        var parts = Path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var crumbs = new List<Breadcrumb>();
        var accumulated = string.Empty;

        for (var i = 0; i < parts.Length; i++)
        {
            accumulated = i == 0 ? parts[i] : $"{accumulated}/{parts[i]}";
            crumbs.Add(new Breadcrumb
            {
                Name = parts[i],
                Path = accumulated,
                Url = $"/browse/{accumulated}",
                IsLast = i == parts.Length - 1
            });
        }

        return crumbs;
    }

    private void SortBy(SortField field)
    {
        if (sortField == field)
        {
            sortDescending = !sortDescending;
        }
        else
        {
            sortField = field;
            sortDescending = false;
        }
    }

    private IEnumerable<FileItem> GetSortedItems()
    {
        var dirs = items.Where(i => i.IsDirectory);
        var files = items.Where(i => !i.IsDirectory);

        dirs = sortField switch
        {
            SortField.Name => sortDescending ? dirs.OrderByDescending(i => i.Name, StringComparer.Ordinal) : dirs.OrderBy(i => i.Name, StringComparer.Ordinal),
            SortField.Modified => sortDescending ? dirs.OrderByDescending(i => i.LastModified) : dirs.OrderBy(i => i.LastModified),
            _ => dirs.OrderBy(i => i.Name, StringComparer.Ordinal)
        };

        files = sortField switch
        {
            SortField.Name => sortDescending ? files.OrderByDescending(i => i.Name, StringComparer.Ordinal) : files.OrderBy(i => i.Name, StringComparer.Ordinal),
            SortField.Size => sortDescending ? files.OrderByDescending(i => i.Size) : files.OrderBy(i => i.Size),
            SortField.Modified => sortDescending ? files.OrderByDescending(i => i.LastModified) : files.OrderBy(i => i.LastModified),
            _ => files.OrderBy(i => i.Name, StringComparer.Ordinal)
        };

        return dirs.Concat(files);
    }

    //--------------------------------------------------------------------------------
    // Types
    //--------------------------------------------------------------------------------

    private sealed record Breadcrumb
    {
        public string Name { get; init; } = string.Empty;
        public string Path { get; init; } = string.Empty;
        public string Url { get; init; } = string.Empty;
        public bool IsLast { get; init; }
    }

    private enum ViewMode
    {
        List,
        Grid
    }

    private enum SortField
    {
        Name,
        Size,
        Modified
    }
}
