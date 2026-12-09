using Application.Common.Exceptions;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Domain.Enums;

namespace Application.Banquets.Services;

public sealed class BanquetTableChecker : IBanquetTableChecker
{
    private readonly IRestaurantTableRepository _tableRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly IReservationRepository _reservationRepository;

    public BanquetTableChecker(
        IRestaurantTableRepository tableRepository,
        IOrderRepository orderRepository,
        IReservationRepository reservationRepository)
    {
        _tableRepository = tableRepository;
        _orderRepository = orderRepository;
        _reservationRepository = reservationRepository;
    }

    public async Task<List<Domain.Entities.RestaurantTable>> LoadTablesAsync(
        int companyId, int restaurantId, IReadOnlyCollection<int> tableIds, CancellationToken cancellationToken)
    {
        var ids = tableIds.Distinct().ToList();
        if (ids.Count == 0)
            throw new BadRequestException("Banket üçün ən azı bir masa seçin.");

        var branchTables = (await _tableRepository.GetForSearchAsync(companyId, restaurantId, cancellationToken))
            .ToDictionary(t => t.Id);

        var tables = new List<Domain.Entities.RestaurantTable>();
        foreach (var id in ids)
        {
            branchTables.TryGetValue(id, out var table);
            if (table is null || table.RestaurantId != restaurantId || !table.IsActive
                || table.Type is RestaurantTableType.Delivery or RestaurantTableType.TakeAway)
                throw new BadRequestException("Seçilmiş masalardan biri bu filial üçün tapılmadı.");
            tables.Add(table);
        }

        return tables;
    }

    public async Task<List<Domain.Entities.RestaurantTable>> LoadHallTablesAsync(
        int companyId, int restaurantId, int sectionId, CancellationToken cancellationToken)
    {
        var inHall = (await _tableRepository.GetForSearchAsync(companyId, restaurantId, cancellationToken))
            .Where(t => t.SectionId == sectionId)
            .ToList();

        var section = inHall.Select(t => t.Section).FirstOrDefault(s => s is not null);
        if (section is null || !section.IsActive || !section.IsBanquet)
            throw new BadRequestException("Seçilmiş banket zalı bu filial üçün tapılmadı.");

        var tables = inHall
            .Where(t => t.IsActive && t.Type is not (RestaurantTableType.Delivery or RestaurantTableType.TakeAway))
            .OrderBy(t => t.Id)
            .ToList();
        if (tables.Count == 0)
            throw new BadRequestException("Bu banket zalında aktiv masa yoxdur.");

        return tables;
    }

    public async Task<string?> GetBusyReasonNowAsync(
        int companyId, Domain.Entities.RestaurantTable table, CancellationToken cancellationToken)
    {
        if (await _orderRepository.HasOpenOrderForTableAsync(table.Id, companyId, cancellationToken))
            return "Dolu: bu masada açıq sifariş var.";

        return null;
    }

    public async Task<Dictionary<int, string>> GetReasonsAsync(
        int companyId, IReadOnlyCollection<Domain.Entities.RestaurantTable> tables, DateTime? start, int durationMinutes,
        CancellationToken cancellationToken)
    {
        var ids = tables.Select(t => t.Id).ToList();

        if (start is { } at)
        {
            var clashes = await _reservationRepository.FindOverlappingForTablesAsync(
                companyId, ids, at, durationMinutes, null, cancellationToken);
            return clashes.ToDictionary(
                c => c.Key,
                c => $"Rezerv: {c.Value.ReservationTime:hh\\:mm} üçün {c.Value.GuestName} adına.");
        }

        var busy = await _orderRepository.GetTableIdsWithOpenOrderAsync(ids, companyId, cancellationToken);
        return busy.ToDictionary(id => id, _ => "Dolu: bu masada açıq sifariş var.");
    }

    public async Task<string?> GetBookedReasonAsync(
        int companyId, Domain.Entities.RestaurantTable table, DateTime start, int durationMinutes, CancellationToken cancellationToken)
    {
        var clash = await _reservationRepository.FindOverlappingAsync(
            companyId, table.Id, start, durationMinutes, null, cancellationToken);

        return clash is null
            ? null
            : $"Rezerv: {clash.ReservationTime:hh\\:mm} üçün {clash.GuestName} adına.";
    }
}
