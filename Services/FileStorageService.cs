using HelpDesk.Services.Interfaces;
using Microsoft.AspNetCore.StaticFiles;

namespace HelpDesk.Services;

public class FileStorageService : IFileStorageService
{
    private readonly string _uploadDirectory;
    private readonly ILogger<FileStorageService> _logger;

    public const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB
    public const int MaxAttachmentsPerTicket = 3;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".pdf", ".txt", ".docx", ".xlsx"
    };

    public FileStorageService(IWebHostEnvironment env, ILogger<FileStorageService> logger)
    {
        _logger = logger;
        // Outside wwwroot: store in Uploads/ directory at content root
        _uploadDirectory = Path.Combine(env.ContentRootPath, "Uploads");

        if (!Directory.Exists(_uploadDirectory))
        {
            Directory.CreateDirectory(_uploadDirectory);
        }
    }

    public static bool IsAllowedExtensionName(string fileName)
{
    if (string.IsNullOrWhiteSpace(fileName))
        return false;

    var extension = Path.GetExtension(fileName);

    return AllowedExtensions.Contains(extension);
}

    public bool IsAllowedExtension(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return false;
        var ext = Path.GetExtension(fileName);
        return AllowedExtensions.Contains(ext);
    }

    public bool IsAllowedSize(long sizeBytes)
    {
        return sizeBytes > 0 && sizeBytes <= MaxFileSizeBytes;
    }

    public async Task<(string filePath, string originalFileName, long fileSize, string contentType)> SaveFileAsync(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            throw new ArgumentException("File is empty", nameof(file));
        }

        var ext = Path.GetExtension(file.FileName);
        if (!AllowedExtensions.Contains(ext))
        {
            throw new InvalidOperationException($"File extension '{ext}' is not permitted.");
        }

        if (file.Length > MaxFileSizeBytes)
        {
            throw new InvalidOperationException($"File size exceeds the 5 MB limit.");
        }

        // Generate GUID-based filename
        var safeFileName = $"{Guid.NewGuid():N}{ext}";
        var fullDestinationPath = Path.Combine(_uploadDirectory, safeFileName);

        using (var stream = new FileStream(fullDestinationPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(stream);
        }

        var provider = new FileExtensionContentTypeProvider();
        if (!provider.TryGetContentType(file.FileName, out var contentType))
        {
            contentType = "application/octet-stream";
        }

        _logger.LogInformation("Stored attachment {OriginalName} as {SafeName} ({Size} bytes)", file.FileName, safeFileName, file.Length);

        return (safeFileName, file.FileName, file.Length, contentType);
    }

    public (bool exists, Stream? stream, string contentType, string fileName) GetFile(string filePath, string originalFileName)
    {
        // Prevent path traversal
        var cleanFileName = Path.GetFileName(filePath);
        var fullPath = Path.Combine(_uploadDirectory, cleanFileName);

        if (!File.Exists(fullPath))
        {
            return (false, null, "application/octet-stream", originalFileName);
        }

        var provider = new FileExtensionContentTypeProvider();
        if (!provider.TryGetContentType(originalFileName, out var contentType))
        {
            contentType = "application/octet-stream";
        }

        var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return (true, stream, contentType, originalFileName);
    }
}
