using Application.Common.Interfaces.Abstracts.İnterfaces;
using Microsoft.Extensions.Configuration;

namespace Infrastructure.Services;

/// <summary>Keeps uploaded files in a folder of this computer — for a restaurant's own server, which runs without MinIO.</summary>
public class LocalFileStorageService : IFileStorageService
{
    private readonly IConfiguration _configuration;
    private readonly FileAddress _address;

    public LocalFileStorageService(IConfiguration configuration, FileAddress address)
    {
        _configuration = configuration;
        _address = address;
    }

    public async Task<string> UploadAsync(
        Stream stream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken)
    {
        var folder = Path.Combine(_configuration["Files:LocalPath"]!, _configuration["Minio:Bucket"]!);
        Directory.CreateDirectory(folder);

        // The name is our own; only the ending of the sent name is kept.
        var objectName = $"{Guid.NewGuid():N}{Path.GetExtension(fileName).ToLowerInvariant()}";

        await using var file = File.Create(Path.Combine(folder, objectName));
        await stream.CopyToAsync(file, cancellationToken);

        return _address.For(objectName);
    }
}
