using Application.Common.Exceptions;
using Domain.Entities;

namespace Application.Finance.Dtos;

internal static class FinanceEntryMapper
{
    public static void Validate(SaveFinanceEntryRequest dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new BadRequestException("Ad boş ola bilməz.");
        if (dto.Amount <= 0)
            throw new BadRequestException("Məbləğ 0-dan böyük olmalıdır.");
        if (!Enum.IsDefined(dto.Type))
            throw new BadRequestException("Növ yanlışdır.");
    }

    public static void Apply(FinanceEntry entry, SaveFinanceEntryRequest dto)
    {
        entry.RestaurantId = dto.RestaurantId is > 0 ? dto.RestaurantId : null;
        entry.Type = dto.Type;
        entry.Name = dto.Name.Trim();
        entry.Amount = dto.Amount;
        entry.EntryDate = dto.EntryDate.Date;
        entry.Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
    }

    public static FinanceEntryResponse Map(FinanceEntry e) => new()
    {
        Id = e.Id,
        RestaurantId = e.RestaurantId,
        Type = e.Type,
        Name = e.Name,
        Amount = e.Amount,
        EntryDate = e.EntryDate,
        Note = e.Note,
        CreatedByUserName = e.CreatedByUser?.FullName,
        CreatedAtUtc = e.CreatedAtUtc,
    };
}
