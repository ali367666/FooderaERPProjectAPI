using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.Returns.Commands.CreateStoreReturn;

public class CreateStoreReturnCommandHandler : IRequestHandler<CreateStoreReturnCommand, StoreReturnResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly StoreReturnProcessor _returns;

    public CreateStoreReturnCommandHandler(
        IStoreRepository repository, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StoreReturnProcessor returns)
    {
        _repository = repository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _returns = returns;
    }

    public async Task<StoreReturnResponse> Handle(CreateStoreReturnCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;

        if (dto.OperationId != Guid.Empty
            && await _repository.GetReturnByOperationAsync(companyId, dto.OperationId, ct) is { } existing)
            return await _returns.MapAsync(existing, ct);

        var prepared = await _returns.PrepareAsync(dto, ct);

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            await _returns.PersistAsync(prepared, ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            throw new BadRequestException("Stok başqa əməliyyatla dəyişdi. Yenidən cəhd edin.");
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(ct);
            if (await _repository.GetReturnByOperationAsync(companyId, dto.OperationId, ct) is { } twin)
                return await _returns.MapAsync(twin, ct);
            throw;
        }

        return await _returns.MapAsync(prepared.Return, ct);
    }
}
