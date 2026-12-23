using Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace Tests;

public class PosLoginThrottleTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly Clock _clock = new();
    private readonly PosLoginThrottle _throttle;

    public PosLoginThrottleTests() => _throttle = new PosLoginThrottle(new MemoryCache(new MemoryCacheOptions()), _clock);

    private void Fail(int times, string terminal = "kassa-1", int company = 1, string ip = "1.1.1.1", bool known = false)
    {
        for (var i = 0; i < times; i++)
            Assert.True(_throttle.TryBegin(company, ip, terminal, known));
    }

    private bool Try(string terminal = "kassa-1", int company = 1, string ip = "1.1.1.1", bool known = false) =>
        _throttle.TryBegin(company, ip, terminal, known);

    [Fact]
    public void The_sixth_attempt_after_five_wrong_ones_is_refused()
    {
        Fail(5);

        Assert.False(Try());
    }

    [Fact]
    public void The_other_terminals_of_the_same_restaurant_go_on_working()
    {
        Fail(5);

        Assert.True(Try("kassa-2"));
    }

    [Fact]
    public void Sending_a_new_terminal_name_each_time_stops_at_the_address_limit()
    {
        for (var i = 0; i < 15; i++)
            Fail(1, "fake-" + i);

        Assert.False(Try("fake-new"));
        Assert.True(Try("kassa-1", ip: "2.2.2.2"));
    }

    [Fact]
    public void A_terminal_that_has_signed_in_before_is_not_closed_by_a_strangers_guesses()
    {
        // Behind a proxy the stranger appears to come from the very same address.
        for (var i = 0; i < 15; i++)
            Fail(1, "stranger-" + i);

        Assert.True(Try(known: true));
        Assert.False(Try("new-device"));
    }

    [Fact]
    public void A_known_terminal_still_has_its_own_limit()
    {
        Fail(5, known: true);

        Assert.False(Try(known: true));
        Assert.False(Try(ip: "2.2.2.2", known: true));
    }

    [Fact]
    public void Ten_minutes_after_the_fifth_the_sign_in_opens_again()
    {
        Fail(4);
        _clock.Now = _clock.Now.AddMinutes(8);
        Fail(1);

        _clock.Now = _clock.Now.AddMinutes(8);
        Assert.False(Try());
        Assert.Equal(TimeSpan.FromMinutes(2), _throttle.LockedFor(1, "1.1.1.1", "kassa-1", false));
        _clock.Now = _clock.Now.AddMinutes(2);
        Assert.True(Try());
    }

    [Fact]
    public void Old_mistakes_are_forgotten()
    {
        Fail(4);
        _clock.Now = _clock.Now.AddHours(1);

        Fail(5);
    }

    [Fact]
    public void Right_sign_ins_do_not_count()
    {
        for (var i = 0; i < 200; i++)
        {
            Assert.True(Try());
            _throttle.Succeeded(1, "1.1.1.1", "kassa-1", false);
        }
    }

    [Fact]
    public void Another_company_is_not_affected()
    {
        Fail(5);

        Assert.True(Try(company: 2));
    }
}
