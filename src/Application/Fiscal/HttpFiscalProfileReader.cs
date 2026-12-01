using System.Text.Json;
using Application.Fiscal.Models;

namespace Application.Fiscal;

public static class HttpFiscalProfileReader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    /// <summary>The profile, or the reason it cannot be used.</summary>
    public static (HttpFiscalProfile? Profile, string? Error) Read(string? settings)
    {
        if (string.IsNullOrWhiteSpace(settings))
            return (null, "Veb cihaz üçün ayarlar (JSON) yazılmayıb.");

        HttpFiscalProfile? profile;
        try
        {
            profile = JsonSerializer.Deserialize<HttpFiscalProfile>(settings, Options);
        }
        catch (JsonException ex)
        {
            return (null, $"Cihaz ayarları düzgün JSON deyil: {ex.Message}");
        }

        if (profile?.Sale is null)
            return (null, "Cihaz ayarlarında \"sale\" (satış sorğusu) olmalıdır.");

        foreach (var call in new[] { profile.Sale, profile.Return, profile.Check }.Where(x => x is not null))
        {
            if (!Uri.TryCreate(call!.Url, UriKind.Absolute, out var url)
                || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
                return (null, "Cihaz ayarlarındakı hər \"url\" http və ya https ünvanı olmalıdır.");
        }

        return (profile, null);
    }
}
