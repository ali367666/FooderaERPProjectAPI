using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using Domain.Entities;
using MediatR;

namespace Application.CompanyDeposits.Commands.AddCompanyDeposit;

public class AddCompanyDepositCommandHandler : IRequestHandler<AddCompanyDepositCommand, BaseResponse>
{
    private readonly ICompanyDepositRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public AddCompanyDepositCommandHandler(ICompanyDepositRepository repository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public async Task<BaseResponse> Handle(AddCompanyDepositCommand command, CancellationToken cancellationToken)
    {
        var amount = Math.Round(command.Request.Amount, 2, MidpointRounding.AwayFromZero);
        if (amount <= 0)
            return new BaseResponse { Success = false, Message = "Depozit məbləği 0-dan böyük olmalıdır." };

        var companyId = _currentUserService.CompanyId;

        // The first deposit is the amount the company starts working with.
        var isOpening = !await _repository.HasOpeningAsync(companyId, cancellationToken);

        await _repository.AddAsync(new CompanyDeposit
        {
            CompanyId = companyId,
            Amount = amount,
            IsOpening = isOpening,
            Note = string.IsNullOrWhiteSpace(command.Request.Note) ? null : command.Request.Note.Trim(),
            CreatedByUserId = _currentUserService.UserId,
        }, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return new BaseResponse
        {
            Success = true,
            Message = isOpening ? "Başlanğıc depozit qeyd olundu." : "Əlavə depozit qeyd olundu."
        };
    }
}
