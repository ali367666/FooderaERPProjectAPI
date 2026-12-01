using System.Globalization;
using System.Text;
using System.Text.Json;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Fiscal;
using Application.Fiscal.Models;
using Domain.Enums;

namespace Infrastructure.Services.Fiscal;

/// <summary>Talks to any register with an HTTP/JSON interface, as described by the device's settings.</summary>
public class CustomHttpFiscalAdapter : IFiscalAdapter
{
    public const string ClientName = "fiscal-http";
    private const int MaxAnswerLength = 100_000;

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly IHttpClientFactory _clients;

    public CustomHttpFiscalAdapter(IHttpClientFactory clients)
    {
        _clients = clients;
    }

    public FiscalDeviceProvider Provider => FiscalDeviceProvider.CustomHttp;

    public Task<FiscalResult> RegisterSaleAsync(
        FiscalDeviceConnection device, FiscalReceipt receipt, CancellationToken ct) =>
        SendAsync(device, profile => profile.Sale, receipt, null, ct);

    public Task<FiscalResult> RegisterReturnAsync(
        FiscalDeviceConnection device, FiscalReceipt receipt, string? originalReceiptNo, CancellationToken ct) =>
        SendAsync(device, profile => profile.Return, receipt, originalReceiptNo, ct);

    public Task<FiscalResult> CheckConnectionAsync(FiscalDeviceConnection device, CancellationToken ct) =>
        SendAsync(device, profile => profile.Check, null, null, ct);

    private async Task<FiscalResult> SendAsync(
        FiscalDeviceConnection device,
        Func<HttpFiscalProfile, HttpFiscalCall?> choose,
        FiscalReceipt? receipt,
        string? originalReceiptNo,
        CancellationToken ct)
    {
        var (profile, problem) = HttpFiscalProfileReader.Read(device.Settings);
        if (profile is null)
            return FiscalResult.Failed(problem!);

        var call = choose(profile);
        if (call is null)
            return FiscalResult.NotSupported("Cihaz ayarlarında bu əməliyyat üçün sorğu yazılmayıb.");

        string Fill(string template, bool asJson) => Replace(template, asJson, device, receipt, originalReceiptNo);

        using var request = new HttpRequestMessage(new HttpMethod(call.Method.ToUpperInvariant()), Fill(call.Url, false));
        if (call.Body is not null)
            request.Content = new StringContent(Fill(call.Body, true), Encoding.UTF8, "application/json");
        foreach (var (name, value) in profile.Headers)
            request.Headers.TryAddWithoutValidation(name, Fill(value, false));

        var client = _clients.CreateClient(ClientName);
        using var response = await client.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        if (text.Length > MaxAnswerLength)
            return FiscalResult.Failed("Cihazın cavabı həddən artıq böyükdür.");

        using var answer = Parse(text);
        var error = Value(answer, call.ErrorPath);

        if (!response.IsSuccessStatusCode)
            return FiscalResult.Failed(error ?? $"Cihaz {(int)response.StatusCode} cavabı qaytardı.");

        if (!string.IsNullOrWhiteSpace(call.SuccessPath)
            && !string.Equals(Value(answer, call.SuccessPath), call.SuccessValue ?? "true", StringComparison.OrdinalIgnoreCase))
            return FiscalResult.Failed(error ?? "Cihaz əməliyyatı təsdiqləmədi.");

        return FiscalResult.Confirmed(Value(answer, call.ReceiptNoPath));
    }

    private static string Replace(
        string template, bool asJson, FiscalDeviceConnection device, FiscalReceipt? receipt, string? originalReceiptNo)
    {
        // Inside a JSON body a text value is escaped, so a product name cannot break the request.
        string Text(string? value) => asJson ? JsonEncodedText.Encode(value ?? string.Empty).ToString() : Uri.EscapeDataString(value ?? string.Empty);

        return template
            .Replace("{{documentNo}}", Text(receipt?.DocumentNo))
            .Replace("{{originalReceiptNo}}", Text(originalReceiptNo))
            .Replace("{{connection}}", asJson ? Text(device.ConnectionInfo) : device.ConnectionInfo ?? string.Empty)
            .Replace("{{total}}", (receipt?.Total ?? 0).ToString(CultureInfo.InvariantCulture))
            .Replace("{{lines}}", JsonSerializer.Serialize(receipt?.Lines ?? Array.Empty<FiscalReceiptLine>(), Json))
            .Replace("{{payments}}", JsonSerializer.Serialize(receipt?.Payments ?? Array.Empty<FiscalReceiptPayment>(), Json));
    }

    private static JsonDocument? Parse(string text)
    {
        try
        {
            return string.IsNullOrWhiteSpace(text) ? null : JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Value(JsonDocument? document, string? path)
    {
        if (document is null || string.IsNullOrWhiteSpace(path))
            return null;

        var current = document.RootElement;
        foreach (var part in path.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.ValueKind == JsonValueKind.Object && current.TryGetProperty(part, out var next))
                current = next;
            else if (current.ValueKind == JsonValueKind.Array && int.TryParse(part, out var index)
                     && index >= 0 && index < current.GetArrayLength())
                current = current[index];
            else
                return null;
        }

        return current.ValueKind switch
        {
            JsonValueKind.String => current.GetString(),
            JsonValueKind.Null => null,
            _ => current.GetRawText()
        };
    }
}
