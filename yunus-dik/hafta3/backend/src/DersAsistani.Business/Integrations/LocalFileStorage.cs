using DersAsistani.Business.Abstract;
using DersAsistani.Business.Options;
using Microsoft.Extensions.Options;

namespace DersAsistani.Business.Integrations;

/// <summary>Geliştirme için yerel disk. İleride aynı arayüzle MinIO / Azure Blob / S3'e geçilebilir.</summary>
public class LocalFileStorage(IOptions<StorageOptions> options) : IFileStorage
{
    private readonly string _root = Path.GetFullPath(options.Value.RootPath);

    public async Task<string> SaveAsync(string relativePath, Stream content, CancellationToken ct = default)
    {
        var fullPath = Resolve(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await using var file = File.Create(fullPath);
        await content.CopyToAsync(file, ct);
        return relativePath;
    }

    public Task DeleteAsync(string relativePath, CancellationToken ct = default)
    {
        var fullPath = Resolve(relativePath);
        if (File.Exists(fullPath))
            File.Delete(fullPath);
        return Task.CompletedTask;
    }

    public Task<Stream> OpenReadAsync(string relativePath, CancellationToken ct = default)
    {
        var fullPath = Resolve(relativePath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("Dosya bulunamadı.", relativePath);
        return Task.FromResult<Stream>(File.OpenRead(fullPath));
    }

    private string Resolve(string relativePath)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_root, relativePath));
        if (!fullPath.StartsWith(_root, StringComparison.Ordinal))
            throw new InvalidOperationException("Geçersiz dosya yolu.");
        return fullPath;
    }
}
