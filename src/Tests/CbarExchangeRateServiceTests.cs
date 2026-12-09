using System.Net;
using Application.Common.Exceptions;
using Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Tests;

/// <summary>The central bank rate: AZN is 1, weekends use Friday, a day without a rate falls back to the day before, a nominal is divided out.</summary>
public class CbarExchangeRateServiceTests
{
    private sealed class Bank : HttpMessageHandler
    {
        public readonly Dictionary<string, string> Days = new();      // "dd.MM.yyyy" -> xml
        public readonly List<string> Asked = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var day = Path.GetFileNameWithoutExtension(request.RequestUri!.AbsolutePath);
            Asked.Add(day);
            return Task.FromResult(Days.TryGetValue(day, out var xml)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(xml) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private readonly Bank _bank = new();

    private CbarExchangeRateService Service() =>
        new(new HttpClient(_bank), NullLogger<CbarExchangeRateService>.Instance);

    private static string Xml(string code, string value, string nominal = "1") =>
        $"<ValCurs><ValType Type=\"x\"><Valute Code=\"{code}\"><Nominal>{nominal}</Nominal><Value>{value}</Value></Valute></ValType></ValCurs>";

    // 2026-06-01 is a Monday.
    private static readonly DateTime Monday = new(2026, 6, 1);

    [Fact]
    public async Task AZN_is_one_without_asking_the_bank()
    {
        Assert.Equal(1m, await Service().GetRateAsync("azn", Monday));
        Assert.Empty(_bank.Asked);
    }

    [Fact]
    public async Task The_rate_of_the_day_is_read_and_remembered()
    {
        _bank.Days["02.06.2026"] = Xml("USD", "1.7000");
        var service = Service();

        Assert.Equal(1.7m, await service.GetRateAsync("USD", Monday.AddDays(1)));
        Assert.Equal(1.7m, await service.GetRateAsync("usd", Monday.AddDays(1)));
        Assert.Single(_bank.Asked);
    }

    [Fact]
    public async Task A_weekend_uses_the_last_working_day()
    {
        _bank.Days["29.05.2026"] = Xml("USD", "1.7000");                      // Friday

        Assert.Equal(1.7m, await Service().GetRateAsync("USD", new DateTime(2026, 5, 31)));   // Sunday
        Assert.Equal(new[] { "29.05.2026" }, _bank.Asked);
    }

    [Fact]
    public async Task A_nominal_is_divided_out_and_a_comma_decimal_is_read()
    {
        _bank.Days["01.06.2026"] = Xml("RUB", "2,10", nominal: "100");

        Assert.Equal(0.021m, await Service().GetRateAsync("RUB", Monday));
    }

    [Fact]
    public async Task A_missing_or_wrong_rate_falls_back_to_the_day_before()
    {
        _bank.Days["02.06.2026"] = Xml("EUR", "1.9");                         // no USD that day
        _bank.Days["01.06.2026"] = Xml("USD", "1.6500");

        Assert.Equal(1.65m, await Service().GetRateAsync("USD", Monday.AddDays(1)));
    }

    [Fact]
    public async Task A_holiday_after_a_weekend_still_reaches_the_day_before_the_weekend()
    {
        // Thursday had a rate; Friday and the Monday itself were holidays.
        _bank.Days["28.05.2026"] = Xml("USD", "1.6800");

        Assert.Equal(1.68m, await Service().GetRateAsync("USD", Monday));
    }

    [Fact]
    public async Task When_no_day_has_the_rate_the_user_gets_a_clear_message()
    {
        var error = await Assert.ThrowsAsync<BadRequestException>(() => Service().GetRateAsync("USD", Monday));

        Assert.Contains("USD", error.Message);
        Assert.Contains("01.06.2026", error.Message);
    }
}
