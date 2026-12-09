using Application.Reservations.Dtos.Response;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

public class ReservationRepository : IReservationRepository
{
    private readonly AppDbContext _context;

    public ReservationRepository(AppDbContext context) => _context = context;

    public async Task<List<Reservation>> GetAllAsync(
        int companyId, DateTime? date, DateTime? dateFrom, DateTime? dateTo, TimeSpan? fromTime, TimeSpan? toTime, CancellationToken ct)
    {
        var q = _context.Reservations
            .Include(r => r.Restaurant)
            .Include(r => r.Table)
            .Include(r => r.BanquetTables).ThenInclude(b => b.Table).ThenInclude(t => t!.Section)
            .Where(r => r.CompanyId == companyId);

        if (date.HasValue)
            q = q.Where(r => r.ReservationDate.Date == date.Value.Date);

        // Inclusive range over whole days; either end may be omitted.
        if (dateFrom.HasValue)
            q = q.Where(r => r.ReservationDate.Date >= dateFrom.Value.Date);

        if (dateTo.HasValue)
            q = q.Where(r => r.ReservationDate.Date <= dateTo.Value.Date);

        // Time range: from fromTime on the first day to the end of the toTime minute on the last day. The first / last day is the
        // range's own end, or the single day; with no day at all the time of day applies to every day.
        var firstDay = (dateFrom ?? date)?.Date;
        var lastDay = (dateTo ?? date)?.Date;
        if (fromTime is { } from)
        {
            if (firstDay is { } first)
                q = q.Where(r => r.ReservationDate.Date > first || r.ReservationTime >= from);
            else
                q = q.Where(r => r.ReservationTime >= from);
        }
        if (toTime is { } to)
        {
            // End of that minute; "23:59" runs to the end of the day.
            var untilExclusive = to + TimeSpan.FromMinutes(1);
            if (untilExclusive < TimeSpan.FromDays(1))
            {
                if (lastDay is { } last)
                    q = q.Where(r => r.ReservationDate.Date < last || r.ReservationTime < untilExclusive);
                else
                    q = q.Where(r => r.ReservationTime < untilExclusive);
            }
        }

        return await q.OrderBy(r => r.ReservationDate)
                      .ThenBy(r => r.ReservationTime)
                      .ToListAsync(ct);
    }

    public Task<Reservation?> GetByIdAsync(int id, int companyId, CancellationToken ct)
        => _context.Reservations
            .Include(r => r.Restaurant)
            .Include(r => r.Table)
            .Include(r => r.BanquetTables).ThenInclude(b => b.Table).ThenInclude(t => t!.Section)
            .FirstOrDefaultAsync(r => r.Id == id && r.CompanyId == companyId, ct);

    public async Task<Reservation?> FindOverlappingAsync(
        int companyId, int tableId, DateTime start, int durationMinutes, int? excludeReservationId, CancellationToken ct)
    {
        var end = start.AddMinutes(durationMinutes);
        var from = start.Date.AddDays(-1);
        var to = start.Date.AddDays(1);

        var candidates = await _context.Reservations
            .AsNoTracking()
            .Where(r => r.CompanyId == companyId
                && (r.TableId == tableId || r.BanquetTables.Any(b => b.TableId == tableId))
                && r.Id != excludeReservationId
                && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed)
                && r.ReservationDate >= from
                && r.ReservationDate <= to)
            .ToListAsync(ct);

        return candidates
            .Select(r => new { Reservation = r, Start = r.ReservationDate.Date + r.ReservationTime })
            .Where(x => x.Start < end && start < x.Start.AddMinutes(x.Reservation.DurationMinutes))
            .OrderBy(x => x.Start)
            .Select(x => x.Reservation)
            .FirstOrDefault();
    }

    public async Task<Dictionary<int, Reservation>> FindOverlappingForTablesAsync(
        int companyId, IReadOnlyCollection<int> tableIds, DateTime start, int durationMinutes, int? excludeReservationId, CancellationToken ct)
    {
        var result = new Dictionary<int, Reservation>();
        if (tableIds.Count == 0)
            return result;

        var end = start.AddMinutes(durationMinutes);
        var from = start.Date.AddDays(-1);
        var to = start.Date.AddDays(1);
        var ids = tableIds.ToList();

        var candidates = await _context.Reservations
            .AsNoTracking()
            .Include(r => r.BanquetTables)
            .Where(r => r.CompanyId == companyId
                && ((r.TableId != null && ids.Contains(r.TableId.Value)) || r.BanquetTables.Any(b => ids.Contains(b.TableId)))
                && r.Id != excludeReservationId
                && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.Confirmed)
                && r.ReservationDate >= from
                && r.ReservationDate <= to)
            .ToListAsync(ct);

        foreach (var x in candidates
                     .Select(r => new { Reservation = r, Start = r.ReservationDate.Date + r.ReservationTime })
                     .Where(x => x.Start < end && start < x.Start.AddMinutes(x.Reservation.DurationMinutes))
                     .OrderBy(x => x.Start))
        {
            var own = x.Reservation.BanquetTables.Select(b => b.TableId);
            if (x.Reservation.TableId is { } single)
                own = own.Append(single);
            foreach (var tableId in own.Where(ids.Contains))
                result.TryAdd(tableId, x.Reservation);
        }

        return result;
    }

    public async Task AddAsync(Reservation reservation, CancellationToken ct)
        => await _context.Reservations.AddAsync(reservation, ct);

    public void Update(Reservation reservation)
        => _context.Reservations.Update(reservation);

    public void Remove(Reservation reservation)
        => _context.Reservations.Remove(reservation);

    public Task SaveChangesAsync(CancellationToken ct)
        => _context.SaveChangesAsync(ct);

    public async Task<ReservationCards> GetCardsAsync(int companyId, int? restaurantId, DateTime date, CancellationToken ct)
    {
        var next = date.AddDays(1);
        var rows = await _context.Reservations.AsNoTracking()
            .Where(r => r.CompanyId == companyId && (restaurantId == null || r.RestaurantId == restaurantId)
                && r.ReservationDate >= date && r.ReservationDate < next && r.Status != ReservationStatus.Cancelled)
            .Select(r => new { r.GuestCount, r.IsBanquet, r.Status })
            .ToListAsync(ct);

        return new ReservationCards(
            rows.Count,
            rows.Where(r => r.Status != ReservationStatus.NoShow).Sum(r => r.GuestCount),
            rows.Count(r => r.IsBanquet),
            rows.Count(r => r.Status is ReservationStatus.Seated or ReservationStatus.Completed));
    }
}
