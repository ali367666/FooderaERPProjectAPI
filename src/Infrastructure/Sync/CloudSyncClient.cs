using System.Net.Http.Json;
using System.Text.Json;
using Application.Common.Exceptions;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;

namespace Infrastructure.Sync;

public class CloudSyncClient : ICloudSyncClient
{
    public const string TokenHeader = "X-Branch-Token";
    public const string UserHeader = "X-Branch-User";
    public const string SchemaHeader = "X-Branch-Schema";

    private readonly HttpClient _http;

    public CloudSyncClient(HttpClient http)
    {
        _http = http;
    }

    public Task<PairServerResponse> PairAsync(
        string cloudUrl, PairServerRequest request, CancellationToken cancellationToken) =>
        PostAsync<PairServerResponse>(cloudUrl, "api/sync/pair", request, token: null, cancellationToken);

    public Task<SnapshotResponse> GetSnapshotAsync(
        string cloudUrl, string token, SnapshotRequest request, CancellationToken cancellationToken) =>
        PostAsync<SnapshotResponse>(cloudUrl, "api/sync/snapshot", request, token, cancellationToken);

    public Task<BranchLicenseResponse> GetLicenseAsync(
        string cloudUrl, string token, CancellationToken cancellationToken) =>
        PostAsync<BranchLicenseResponse>(cloudUrl, "api/sync/license", new { }, token, cancellationToken);

    public Task SendSecurityAlertAsync(
        string cloudUrl, string token, SecurityAlertRequest request, CancellationToken cancellationToken) =>
        PostAsync<object>(cloudUrl, "api/sync/security-alert", request, token, cancellationToken);

    public Task<ReleaseResponse> GetReleaseAsync(
        string cloudUrl, string token, CancellationToken cancellationToken) =>
        PostAsync<ReleaseResponse>(cloudUrl, "api/sync/release", new { }, token, cancellationToken);

    public async Task DownloadPackageAsync(
        string cloudUrl, string token, Func<Stream, Task> save, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, $"{cloudUrl.TrimEnd('/')}/api/sync/release/package");
        message.Headers.Add(TokenHeader, token);
        // The timeout of the client covers only the answer's beginning here: the package may take long.
        using var response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new BadRequestException(await ReadRefusalAsync(response, cancellationToken));

        await using var package = await response.Content.ReadAsStreamAsync(cancellationToken);
        await save(package);
    }

    public async Task<ForwardedResponse> ForwardAsync(
        string cloudUrl, string token, ForwardedRequest request, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(
            new HttpMethod(request.Method), $"{cloudUrl.TrimEnd('/')}{request.PathAndQuery}");
        message.Headers.Add(TokenHeader, token);
        message.Headers.Add(UserHeader, request.UserId.ToString());
        message.Headers.Add(SchemaHeader, request.SchemaVersion);
        if (request.Body.Length > 0 || request.ContentType is not null)
        {
            message.Content = new ByteArrayContent(request.Body);
            if (request.ContentType is not null)
                message.Content.Headers.TryAddWithoutValidation("Content-Type", request.ContentType);
        }

        try
        {
            using var response = await _http.SendAsync(message, cancellationToken);
            return new ForwardedResponse
            {
                StatusCode = (int)response.StatusCode,
                ContentType = response.Content.Headers.ContentType?.ToString(),
                Body = await response.Content.ReadAsByteArrayAsync(cancellationToken)
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new CloudUnreachableException(
                "İnternet yoxdur: bu dəyişiklik üçün internet lazımdır. Satış davam edir.");
        }
    }

    public Task<UploadResponse> UploadAsync(
        string cloudUrl, string token, UploadRequest request, CancellationToken cancellationToken) =>
        PostAsync<UploadResponse>(cloudUrl, "api/sync/upload", request, token, cancellationToken);

    public Task<List<IdBlockResponse>> GetIdBlocksAsync(
        string cloudUrl, string token, IReadOnlyCollection<string> tables, CancellationToken cancellationToken) =>
        PostAsync<List<IdBlockResponse>>(
            cloudUrl, "api/sync/id-blocks", new IdBlocksRequest { Tables = tables.ToList() }, token, cancellationToken);

    private async Task<T> PostAsync<T>(
        string cloudUrl, string path, object body, string? token, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, $"{cloudUrl.TrimEnd('/')}/{path}")
        {
            Content = JsonContent.Create(body, body.GetType())
        };
        if (token is not null)
            message.Headers.Add(TokenHeader, token);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(message, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new BadRequestException("Buluda qoşulmaq alınmadı. İnterneti və ünvanı yoxlayın.");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw new BadRequestException(await ReadRefusalAsync(response, cancellationToken));

            return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
                ?? throw new BadRequestException("Buluddan boş cavab gəldi.");
        }
    }

    private static async Task<string> ReadRefusalAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var fallback = $"Bulud sorğunu qəbul etmədi ({(int)response.StatusCode}).";
        try
        {
            var json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            foreach (var property in json.EnumerateObject())
                if (property.Name.Equals("message", StringComparison.OrdinalIgnoreCase))
                    return property.Value.GetString() ?? fallback;
            return fallback;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException)
        {
            return fallback;
        }
    }
}
