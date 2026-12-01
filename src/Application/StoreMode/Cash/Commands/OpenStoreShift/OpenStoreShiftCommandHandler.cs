using Application.StoreMode.Cash.Dtos;
using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.Cash.Commands.OpenStoreShift;

public class OpenStoreShiftCommandHandler : StoreCashHandlerBase, IRequestHandler<OpenStoreShiftCommand, StoreShiftResponse>
{
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public OpenStoreShiftCommandHandler(
        IStoreRepository repository, IStoreCustomerRepository customers, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(repository, customers, currentUser)
    {
        _access = access;
    }

    public async Task<StoreShiftResponse> Handle(OpenStoreShiftCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;
        var dto = command.Request;

        if (dto.OpeningCash < 0)
            throw new BadRequestException("İlkin nağd məbləğ mənfi ola bilməz.");

        var register = await _repository.GetRegisterAsync(dto.StoreCashRegisterId, companyId, ct)
            ?? throw new BadRequestException("Kassa tapılmadı.");
        if (!register.IsActive)
            throw new BadRequestException("Bu kassa aktiv deyil.");
        await _access.EnsureBranchAsync(register.RestaurantId, ct);
        if (await _repository.GetOpenShiftForRegisterAsync(register.Id, ct) is not null)
            throw new BadRequestException("Bu kassada artıq açıq növbə var.");
        if (await _repository.GetOpenShiftForUserAsync(companyId, userId, ct) is { } mine)
            throw new BadRequestException($"Sizin \"{mine.StoreCashRegister.Name}\" kassasında açıq növbəniz var. Əvvəlcə onu bağlayın.");

        var shift = new StoreCashShift
        {
            CompanyId = companyId,
            StoreCashRegisterId = register.Id,
            RestaurantId = register.RestaurantId,
            CashierUserId = userId,
            OpenedAtUtc = DateTime.UtcNow,
            OpeningCash = Math.Round(dto.OpeningCash, 2, MidpointRounding.AwayFromZero),
            CreatedByUserId = userId,
        };
        await _repository.AddShiftAsync(shift, ct);

        try
        {
            await _repository.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // The unique index allows one open shift per till; this is the race of two openers.
            throw new BadRequestException("Bu kassada artıq açıq növbə var.");
        }

        shift.StoreCashRegister = register;
        var names = await _repository.GetUserNamesAsync(new[] { userId }, ct);
        return StoreShiftMapper.ToResponse(shift, names);
    }
}
