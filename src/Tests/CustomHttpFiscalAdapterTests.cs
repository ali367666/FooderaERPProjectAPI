using System.Net;
using Application.Fiscal.Models;
using Domain.Enums;
using Infrastructure.Services.Fiscal;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>The adapter for any register with an HTTP/JSON interface: the request is built from the device's settings, the answer decides success.</summary>
public class CustomHttpFiscalAdapterTests
{
    private sealed class Fake : HttpMessageHandler
    {
        public HttpRequestMessage? Request;
        public string? Body;
        public HttpStatusCode Status = HttpStatusCode.OK;
        public string Answer = "{\"ok\":true,\"receipt\":{\"no\":\"R-77\"}}";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(Status) { Content = new StringContent(Answer) };
        }
    }

    private const string Profile = """
        {
          "headers": { "X-Key": "k-{{connection}}" },
          "sale":   { "method": "post", "url": "http://kassa/sale?doc={{documentNo}}", "body": "{\"doc\":\"{{documentNo}}\",\"total\":{{total}},\"lines\":{{lines}},\"pay\":{{payments}}}",
                      "successPath": "ok", "receiptNoPath": "receipt.no", "errorPath": "error" },
          "return": { "method": "POST", "url": "http://kassa/return", "body": "{\"orig\":\"{{originalReceiptNo}}\"}", "receiptNoPath": "receipt.no", "errorPath": "message" },
          "check":  { "method": "GET", "url": "http://kassa/ping" }
        }
        """;

    private readonly Fake _http = new();

    private FiscalDeviceConnection Device(string? settings = Profile) =>
        new(1, "Kassa", FiscalDeviceProvider.CustomHttp, "KONN", settings);

    private CustomHttpFiscalAdapter Adapter()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(CustomHttpFiscalAdapter.ClientName).Returns(_ => new HttpClient(_http, disposeHandler: false));
        return new CustomHttpFiscalAdapter(factory);
    }

    private static FiscalReceipt Receipt(string doc = "S-1") => new(doc, 12.5m,
        new List<FiscalReceiptLine> { new("Çay \"qara\"", 2, 6.25m, 12.5m, 18) },
        new List<FiscalReceiptPayment> { new("Cash", 12.5m) });

    [Fact]
    public async Task A_sale_fills_the_url_headers_and_json_body_from_the_receipt()
    {
        var result = await Adapter().RegisterSaleAsync(Device(), Receipt("S 1&x"), default);

        Assert.True(result.IsConfirmed);
        Assert.Equal("R-77", result.ReceiptNo);
        Assert.Equal(HttpMethod.Post, _http.Request!.Method);
        Assert.Equal("http://kassa/sale?doc=S%201%26x", _http.Request.RequestUri!.AbsoluteUri);     // the number cannot add query parts
        Assert.Equal("k-KONN", _http.Request.Headers.GetValues("X-Key").Single());
        using var body = System.Text.Json.JsonDocument.Parse(_http.Body!);                          // still valid JSON
        Assert.Equal(12.5m, body.RootElement.GetProperty("total").GetDecimal());
        Assert.Equal("Çay \"qara\"", body.RootElement.GetProperty("lines")[0].GetProperty("name").GetString());
        Assert.Equal("Cash", body.RootElement.GetProperty("pay")[0].GetProperty("method").GetString());
    }

    [Fact]
    public async Task A_quote_in_the_receipt_number_cannot_break_the_json_body()
    {
        await Adapter().RegisterSaleAsync(Device(), Receipt("a\"b"), default);

        using var body = System.Text.Json.JsonDocument.Parse(_http.Body!);
        Assert.Equal("a\"b", body.RootElement.GetProperty("doc").GetString());
    }

    [Fact]
    public async Task A_return_sends_the_original_receipt_number_and_the_check_has_no_body()
    {
        await Adapter().RegisterReturnAsync(Device(), Receipt(), "R-ORIG", default);
        Assert.Contains("R-ORIG", _http.Body);

        await Adapter().CheckConnectionAsync(Device(), default);
        Assert.Equal(HttpMethod.Get, _http.Request!.Method);
        Assert.Null(_http.Body);
    }

    [Fact]
    public async Task A_device_that_does_not_confirm_fails_with_its_own_error_text()
    {
        _http.Answer = "{\"ok\":false,\"error\":\"kağız bitib\"}";

        var result = await Adapter().RegisterSaleAsync(Device(), Receipt(), default);

        Assert.Equal((StoreFiscalStatus.Failed, "kağız bitib"), (result.Status, result.Error));
    }

    [Fact]
    public async Task An_error_status_fails_even_with_an_unreadable_answer_and_names_the_code()
    {
        _http.Status = HttpStatusCode.BadGateway;
        _http.Answer = "<html>oops</html>";

        var result = await Adapter().RegisterSaleAsync(Device(), Receipt(), default);

        Assert.Equal(StoreFiscalStatus.Failed, result.Status);
        Assert.Contains("502", result.Error);
    }

    [Fact]
    public async Task Without_a_success_rule_a_good_status_is_enough_and_a_missing_receipt_number_is_null()
    {
        _http.Answer = "";

        var result = await Adapter().RegisterReturnAsync(Device(), Receipt(), "R", default);

        Assert.True(result.IsConfirmed);
        Assert.Null(result.ReceiptNo);
    }

    [Fact]
    public async Task Bad_settings_or_a_missing_request_are_reported_without_sending_anything()
    {
        var noSettings = await Adapter().RegisterSaleAsync(Device(null), Receipt(), default);
        var notJson = await Adapter().RegisterSaleAsync(Device("{bad"), Receipt(), default);
        var badUrl = await Adapter().RegisterSaleAsync(Device("{\"sale\":{\"method\":\"POST\",\"url\":\"ftp://x\"}}"), Receipt(), default);
        var noReturn = await Adapter().RegisterReturnAsync(Device("{\"sale\":{\"method\":\"POST\",\"url\":\"http://x\"}}"), Receipt(), "R", default);

        Assert.All(new[] { noSettings, notJson, badUrl }, r => Assert.Equal(StoreFiscalStatus.Failed, r.Status));
        Assert.Equal(StoreFiscalStatus.NotSupported, noReturn.Status);
        Assert.Null(_http.Request);
    }

    [Fact]
    public async Task An_oversized_answer_is_refused()
    {
        _http.Answer = new string('x', 100_001);

        var result = await Adapter().RegisterSaleAsync(Device(), Receipt(), default);

        Assert.Equal(StoreFiscalStatus.Failed, result.Status);
    }
}
