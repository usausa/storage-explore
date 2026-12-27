namespace StorageExplore.Endpoints;

using Microsoft.AspNetCore.Mvc;

using StorageExplore.Helpers;
using StorageExplore.Services;

public static class FileEndpoint
{
    //--------------------------------------------------------------------------------
    // Mapping
    //--------------------------------------------------------------------------------

    public static void MapFileEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/files");

        group.MapGet("/download/{bucket}/{**path}", HandleDownload);
        group.MapGet("/preview/{bucket}/{**path}", HandlePreview);
        group.MapGet("/thumbnail/{bucket}/{**path}", HandleThumbnail);
        group.MapPost("/upload/{bucket}/{**path}", HandleUpload)
            .WithFormOptions(multipartBodyLengthLimit: long.MaxValue)
            .WithRequestTimeout(TimeSpan.FromHours(1));
    }

    //--------------------------------------------------------------------------------
    // Handler
    //--------------------------------------------------------------------------------

    private static IResult HandleDownload(
        string bucket,
        string path,
        FileStorageService storage)
    {
        var fileInfo = storage.GetFileInfo(bucket, path);
        if (fileInfo is null)
        {
            return Results.NotFound();
        }

#pragma warning disable CA2000
        var stream = storage.OpenRead(bucket, path);
#pragma warning restore CA2000
        if (stream is null)
        {
            return Results.NotFound();
        }

        return Results.Stream(stream, "application/octet-stream", fileDownloadName: fileInfo.Name, enableRangeProcessing: false);
    }

    private static IResult HandlePreview(
        HttpContext context,
        string bucket,
        string path,
        FileStorageService storage)
    {
        var fileInfo = storage.GetFileInfo(bucket, path);
        if (fileInfo is null)
        {
            return Results.NotFound();
        }

#pragma warning disable CA2000
        var stream = storage.OpenRead(bucket, path);
#pragma warning restore CA2000
        if (stream is null)
        {
            return Results.NotFound();
        }

        return CreatePreviewResult(context, stream, MediaHelper.GetContentType(fileInfo.Extension), fileInfo.Name);
    }

    private static IResult HandleThumbnail(
        HttpContext context,
        string bucket,
        string path,
        FileStorageService storage)
    {
        var fileInfo = storage.GetFileInfo(bucket, path);
        if (fileInfo is null)
        {
            return Results.NotFound();
        }

        if (!MediaHelper.HasThumbnail(fileInfo.Extension))
        {
            return Results.NoContent();
        }

#pragma warning disable CA2000
        var stream = storage.OpenRead(bucket, path);
#pragma warning restore CA2000
        if (stream is null)
        {
            return Results.NotFound();
        }

        return CreatePreviewResult(context, stream, MediaHelper.GetContentType(fileInfo.Extension), fileInfo.Name);
    }

    private static IResult CreatePreviewResult(HttpContext context, Stream stream, string contentType, string fileName)
    {
        context.Response.Headers["Content-Security-Policy"] = "sandbox";
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        var inline = (contentType.StartsWith("image/", StringComparison.Ordinal) && (contentType != "image/svg+xml")) ||
                     contentType.StartsWith("video/", StringComparison.Ordinal) ||
                     contentType.StartsWith("audio/", StringComparison.Ordinal) ||
                     (contentType is "application/pdf" or "text/plain");
        return Results.Stream(stream, contentType, fileDownloadName: inline ? null : fileName, enableRangeProcessing: true);
    }

    private static async ValueTask<IResult> HandleUpload(
        string bucket,
        string? path,
        [FromForm] string relativePath,
        IFormFile files,
        FileStorageService storage)
    {
        var fileName = GetFileName(relativePath);
        if (fileName.Length == 0)
        {
            return Results.BadRequest("Invalid file name.");
        }

        var targetPath = String.IsNullOrEmpty(path) ? relativePath : $"{path}/{relativePath}";
        if (storage.ResolvePath(bucket, targetPath) is null)
        {
            return Results.BadRequest("Invalid path.");
        }

        await using var stream = files.OpenReadStream();
        await storage.SaveFileAsync(bucket, targetPath, stream);

        return Results.Ok(new { name = fileName, size = files.Length, path = targetPath });
    }

    private static string GetFileName(string value)
    {
        var index = value.LastIndexOfAny(['/', '\\']);
        var name = index >= 0 ? value[(index + 1)..] : value;
        return (name is "." or "..") ? string.Empty : name;
    }
}
