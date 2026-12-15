using Microsoft.AspNetCore.Http;

namespace HelpDesk.Services.Interfaces;

public interface IFileStorageService
{
    Task<(string filePath, string originalFileName, long fileSize, string contentType)> SaveFileAsync(IFormFile file);
    (bool exists, Stream? stream, string contentType, string fileName) GetFile(string filePath, string originalFileName);
    bool IsAllowedExtension(string fileName);
    bool IsAllowedSize(long sizeBytes);
}
