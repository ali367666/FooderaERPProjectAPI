using Application.Common.Interfaces.Abstracts.Services;
using Application.Sync.Dtos.Response;
using Microsoft.Extensions.Options;

namespace Infrastructure.Sync.Updates;

/// <summary>Cloud: serves the files the developer put there. It holds no signing key and cannot make a release.</summary>
public class ReleaseStore : IReleaseStore
{
    private readonly string? _folder;

    public ReleaseStore(IOptions<UpdateOptions> options)
    {
        _folder = options.Value.Path;
    }

    public ReleaseResponse Read()
    {
        var manifest = Find("release.json");
        var signature = Find("release.sig");
        if (manifest is null || signature is null || Find("package.zip") is null)
            return new ReleaseResponse();

        return new ReleaseResponse
        {
            Manifest = File.ReadAllText(manifest),
            Signature = File.ReadAllText(signature).Trim()
        };
    }

    public Stream? OpenPackage() =>
        Find("package.zip") is { } package
            ? new FileStream(package, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true)
            : null;

    private string? Find(string name)
    {
        if (string.IsNullOrWhiteSpace(_folder))
            return null;
        var file = System.IO.Path.Combine(_folder, name);
        return File.Exists(file) ? file : null;
    }
}
