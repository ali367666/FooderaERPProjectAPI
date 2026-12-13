using System.Security.Cryptography;
using System.Text.Json;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Sync.Dtos.Response;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Sync.Updates;

/// <summary>
/// Restaurant: keeps a fetched release until the nightly task installs it. Only a damaged download is refused here;
/// whether the release is genuine is checked by that task, with a key this service cannot change.
/// </summary>
public class UpdateInbox : IUpdateInbox
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private readonly UpdateOptions _options;
    private readonly ILogger<UpdateInbox> _logger;

    public UpdateInbox(IOptions<UpdateOptions> options, ILogger<UpdateInbox> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public bool IsEnabled =>
        !string.IsNullOrWhiteSpace(_options.InboxPath) && !string.IsNullOrWhiteSpace(_options.VersionFile);

    public bool Wants(ReleaseResponse release)
    {
        var offered = Parse(release);
        if (offered is null || release.Signature is null || !Version.TryParse(offered.Version, out var version))
            return false;

        if (File.Exists(_options.VersionFile)
            && Version.TryParse(File.ReadAllText(_options.VersionFile).Trim(), out var installed) && version <= installed)
            return false;

        var waiting = Path.Combine(_options.InboxPath!, "release.json");
        return !File.Exists(waiting) || File.ReadAllText(waiting) != release.Manifest;
    }

    public async Task SaveAsync(ReleaseResponse release, Stream package, CancellationToken cancellationToken)
    {
        var offered = Parse(release)!;
        Directory.CreateDirectory(_options.InboxPath!);
        var ready = Path.Combine(_options.InboxPath!, "release.json");
        var part = Path.Combine(_options.InboxPath!, "package.part");
        File.Delete(ready);

        await using (var file = File.Create(part))
            await package.CopyToAsync(file, cancellationToken);

        string hash;
        await using (var file = File.OpenRead(part))
            hash = Convert.ToHexString(await SHA256.HashDataAsync(file, cancellationToken));
        if (!hash.Equals(offered.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(part);
            throw new InvalidOperationException("The downloaded update is damaged; it will be fetched again.");
        }

        File.Move(part, Path.Combine(_options.InboxPath!, "package.zip"), overwrite: true);
        await File.WriteAllTextAsync(Path.Combine(_options.InboxPath!, "release.sig"), release.Signature, cancellationToken);
        // Written last: its presence says the other two are complete.
        await File.WriteAllTextAsync(ready, release.Manifest, cancellationToken);
        _logger.LogInformation("Version {Version} is downloaded and will be installed tonight.", offered.Version);
    }

    private static ReleaseManifest? Parse(ReleaseResponse release)
    {
        if (release.Manifest is null)
            return null;
        try
        {
            return JsonSerializer.Deserialize<ReleaseManifest>(release.Manifest, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
