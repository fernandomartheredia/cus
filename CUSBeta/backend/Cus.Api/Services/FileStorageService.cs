using Cus.Api.Infrastructure;
using Microsoft.Extensions.Options;

namespace Cus.Api.Services;

public sealed class FileStorageService
{
    private readonly string _pdfDirectory;

    public FileStorageService(IOptions<StorageOptions> options, IWebHostEnvironment environment)
    {
        var configuredPath = options.Value.PdfDirectory;
        _pdfDirectory = Path.GetFullPath(Path.Combine(environment.ContentRootPath, configuredPath));
        Directory.CreateDirectory(_pdfDirectory);
    }

    public async Task<string> SavePdfAsync(string fileName, byte[] content)
    {
        var safeName = string.Join("_", fileName.Split(Path.GetInvalidFileNameChars()));
        var storageKey = $"{DateTime.UtcNow:yyyyMMdd}/{Guid.NewGuid():N}_{safeName}";
        var fullPath = Path.Combine(_pdfDirectory, storageKey);
        var directory = Path.GetDirectoryName(fullPath) ?? _pdfDirectory;
        Directory.CreateDirectory(directory);
        await File.WriteAllBytesAsync(fullPath, content);
        return storageKey.Replace('\\', '/');
    }

    public async Task<byte[]> ReadPdfAsync(string storageKey)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_pdfDirectory, storageKey));
        var root = _pdfDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
        {
            throw ApiException.NotFound("PDF file not found.");
        }

        return await File.ReadAllBytesAsync(fullPath);
    }
}
