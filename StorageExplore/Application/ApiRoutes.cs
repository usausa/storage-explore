namespace StorageExplore.Application;

public static class ApiRoutes
{
    public static string Download(string bucket, string path) =>
        $"/api/files/download/{Uri.EscapeDataString(bucket)}/{EncodePathSegments(path)}";

    public static string Preview(string bucket, string path) =>
        $"/api/files/preview/{Uri.EscapeDataString(bucket)}/{EncodePathSegments(path)}";

    public static string Thumbnail(string bucket, string path, long ticks) =>
        $"/api/files/thumbnail/{Uri.EscapeDataString(bucket)}/{EncodePathSegments(path)}?t={ticks}";

    public static string Upload(string bucket, string path) =>
        $"/api/files/upload/{Uri.EscapeDataString(bucket)}/{EncodePathSegments(path)}";

    public static string Browse(string path) =>
        String.IsNullOrEmpty(path) ? "/" : $"/browse/{EncodePathSegments(path)}";

    private static string EncodePathSegments(string path)
    {
        if (String.IsNullOrEmpty(path))
        {
            return string.Empty;
        }

        return String.Join('/', path.Split('/').Select(Uri.EscapeDataString));
    }
}
