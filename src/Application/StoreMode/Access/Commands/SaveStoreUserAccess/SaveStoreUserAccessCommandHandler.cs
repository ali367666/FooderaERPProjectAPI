using Application.StoreMode.Access.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Access.Commands.SaveStoreUserAccess;

public class SaveStoreUserAccessCommandHandler : IRequestHandler<SaveStoreUserAccessCommand, StoreUserAccessResponse>
{
    private readonly IStoreAccessRepository _repository;
    private readonly IStoreRepository _store;
    private readonly ICurrentUserService _currentUser;

    public SaveStoreUserAccessCommandHandler(
        IStoreAccessRepository repository, IStoreRepository store, ICurrentUserService currentUser)
    {
        _repository = repository;
        _store = store;
        _currentUser = currentUser;
    }

    public async Task<StoreUserAccessResponse> Handle(SaveStoreUserAccessCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var ids = command.Request.BranchIds.Distinct().ToList();
        foreach (var id in ids)
            if (!await _store.BranchExistsAsync(companyId, id, ct))
                throw new BadRequestException("Filial tapılmadı.");

        await _repository.ReplaceBranchIdsAsync(companyId, command.UserId, ids, ct);
        return new StoreUserAccessResponse { UserId = command.UserId, BranchIds = ids };
    }
}
