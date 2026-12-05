namespace Application.Common.Helpers;

/// <summary>
/// The table-rental timer of an order. It runs from <c>TableRentalStartedAt</c>; a pause stamps <c>TableRentalPausedAt</c> (the time stops
/// counting) and resuming moves the start forward by the length of the pause, so the elapsed time is always a plain difference. The final
/// stop (done by the payment) fixes the amount.
/// </summary>
public static class TableRentalClock
{
    /// <summary>Started and not yet stopped (running or paused).</summary>
    public static bool IsActive(Domain.Entities.Order order) =>
        order.TableRentalStartedAt is not null && order.TableRentalStoppedAt is null;

    public static bool IsPaused(Domain.Entities.Order order) => IsActive(order) && order.TableRentalPausedAt is not null;

    public static bool IsRunning(Domain.Entities.Order order) => IsActive(order) && order.TableRentalPausedAt is null;

    /// <summary>The time counted so far: until the stop, else until the pause, else until <paramref name="now"/>.</summary>
    public static TimeSpan Elapsed(Domain.Entities.Order order, DateTime now)
    {
        if (order.TableRentalStartedAt is not { } started)
            return TimeSpan.Zero;
        var end = order.TableRentalStoppedAt ?? order.TableRentalPausedAt ?? now;
        return end > started ? end - started : TimeSpan.Zero;
    }

    public static void Pause(Domain.Entities.Order order, DateTime now) => order.TableRentalPausedAt = now;

    public static void Resume(Domain.Entities.Order order, DateTime now)
    {
        if (order.TableRentalPausedAt is not { } pausedAt)
            return;
        order.TableRentalStartedAt = order.TableRentalStartedAt!.Value + (now > pausedAt ? now - pausedAt : TimeSpan.Zero);
        order.TableRentalPausedAt = null;
    }

    /// <summary>Ends the timer for good and fixes the amount; a paused timer ends where it paused. Does nothing when it is not active.</summary>
    public static void Stop(Domain.Entities.Order order, DateTime now)
    {
        if (!IsActive(order))
            return;
        order.TableRentalStoppedAt = order.TableRentalPausedAt ?? now;
        order.TableRentalPausedAt = null;
        var hours = (decimal)(order.TableRentalStoppedAt.Value - order.TableRentalStartedAt!.Value).TotalHours;
        order.TableRentalAmount = Math.Round((order.Table?.HourlyRate ?? 0) * Math.Max(0, hours), 2);
    }
}
