using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.CashMovement.Dtos.Response;
using AutoMapper;
using Domain.Entities;
using MediatR;

namespace Application.CashMovement.Commands.CreateCashExpenseCategory;

public class CreateCashExpenseCategoryCommandHandler : IRequestHandler<CreateCashExpenseCategoryCommand, CashExpenseCategoryResponse>
{
    private readonly ICashExpenseCategoryRepository _categories;
    private readonly IMapper _mapper;
    private readonly ICurrentUserService _currentUser;

    public CreateCashExpenseCategoryCommandHandler(
        ICashExpenseCategoryRepository categories, IMapper mapper, ICurrentUserService currentUser)
    {
        _categories = categories;
        _mapper = mapper;
        _currentUser = currentUser;
    }

    public async Task<CashExpenseCategoryResponse> Handle(CreateCashExpenseCategoryCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var name = command.Request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 100)
            throw new BadRequestException("Kateqoriya adı 1-100 simvol olmalıdır.");
        if (await _categories.NameExistsAsync(companyId, name, ct))
            throw new BadRequestException("Bu adda xərc kateqoriyası artıq var.");

        var category = new CashExpenseCategory { CompanyId = companyId, Name = name };
        await _categories.AddAsync(category, ct);
        await _categories.SaveChangesAsync(ct);
        return _mapper.Map<CashExpenseCategoryResponse>(category);
    }
}
