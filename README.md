# Storage Explore

Browser-based file storage manager for browsing and managing files on a local disk.

<img src="Document/image.png" title="Image" width="50%">

## Configuration

Set storage locations with `Storage:Buckets`:

```json
{
  "Storage": {
    "Buckets": {
      "Documents": "D:\\Storage\\Documents",
      "Images": "../storage/Images"
    }
  }
}
```

Relative bucket paths resolve from the application directory. The service account needs read/write permissions for the selected directories. Paths outside a bucket, including traversal and symbolic links, are rejected.

There is no built-in authentication. The application listens on `http://localhost:5000` by default. When changing it with `ASPNETCORE_URLS`, restrict access with a reverse proxy or network controls.

## Features

- **File listing** — Browse files and folders with list or grid view
- **Upload** — Upload multiple files at once via drag & drop or file picker
- **Download** — Download files directly from the browser
- **Preview** — View images, videos, audio, PDF, and text inline
- **Folder management** — Create, delete, and rename files and folders
- **Multiple buckets** — Define multiple storage locations in the config and switch between them
