using System.Text.RegularExpressions;
using Application.Common.Interfaces.Abstracts.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Sync;

public partial class CloudFileMirror : ICloudFileMirror
{
    private const long MaxBytes = 20 * 1024 * 1024;

    private readonly HttpClient _http;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CloudFileMirror> _logger;

    public CloudFileMirror(HttpClient http, IConfiguration configuration, ILogger<CloudFileMirror> logger)
    {
        _http = http;
        _configuration = configuration;
        _logger = logger;
        _http.MaxResponseContentBufferSize = MaxBytes;
    }

    // Our own upload names: nothing that could leave the folder.
    [GeneratedRegex(@"^[A-Za-z0-9_-][A-Za-z0-9._-]*$")]
    private static partial Regex SafeName();

    public async Task DownloadMissingAsync(IReadOnlyCollection<string> addresses, CancellationToken cancellationToken)
    {
        var root = _configuration["Files:LocalPath"];
        var bucket = _configuration["Minio:Bucket"];
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(bucket))
            return;

        var folder = Path.Combine(root, bucket);
        Directory.CreateDirectory(folder);

        foreach (var address in addresses)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                continue;

            var parts = uri.AbsolutePath.Trim('/').Split('/');
            if (parts.Length != 2 || parts[0] != bucket || !SafeName().IsMatch(parts[1]))
                continue;

            var target = Path.Combine(folder, parts[1]);
            if (File.Exists(target))
                continue;

            try
            {
                var bytes = await _http.GetByteArrayAsync(uri, cancellationToken);
                // Written under another name first: a half downloaded picture must not look finished.
                await File.WriteAllBytesAsync(target + ".part", bytes, cancellationToken);
                File.Move(target + ".part", target, overwrite: true);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException
                                       && !cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Could not download {File}", parts[1]);
            }
        }
    }
}
