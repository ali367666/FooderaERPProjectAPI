using Application.Reservations.Dtos.Response;
using Domain.Entities;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IReservationRepository
{
    /// <summary>
    /// Reservations of the company. The days are whole days; with <paramref name="fromTime"/> / <paramref name="toTime"/> they are narrowed to a time
    /// range: from fromTime on the first day to the end of the toTime minute on the last day (and with no day at all, the time of day on every day).
    /// </summary>
    Task<List<Reservation>> GetAllAsync(
        int companyId, DateTime? date, DateTime? dateFrom, DateTime? dateTo, TimeSpan? fromTime, TimeSpan? toTime, CancellationToken ct);
    Task<Reservation?> GetByIdAsync(int id, int companyId, CancellationToken ct);

    /// <summary>
    /// A pending/confirmed reservation on the table whose time span overlaps [start, start + duration) —
    /// used to stop two parties being booked on one table at the same time.
    /// </summary>
    Task<Reservation?> FindOverlappingAsync(
        int companyId, int tableId, DateTime start, int durationMinutes, int? excludeReservationId, CancellationToken ct);
    /// <summary>
    /// The same check as <see cref="FindOverlappingAsync"/> for many tables in one query: the earliest overlapping reservation per table
    /// (a table with no clash is not in the result).
    /// </summary>
    Task<Dictionary<int, Reservation>> FindOverlappingForTablesAsync(
        int companyId, IReadOnlyCollection<int> tableIds, DateTime start, int durationMinutes, int? excludeReservationId, CancellationToken ct);
    Task AddAsync(Reservation reservation, CancellationToken ct);
    void Update(Reservation reservation);
    void Remove(Reservation reservation);
    Task SaveChangesAsync(CancellationToken ct);

    Task<ReservationCards> GetCardsAsync(int companyId, int? restaurantId, DateTime date, CancellationToken ct);
}
