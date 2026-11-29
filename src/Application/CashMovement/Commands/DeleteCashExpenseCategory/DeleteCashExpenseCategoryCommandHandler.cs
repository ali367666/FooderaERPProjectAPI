using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.CashMovement.Commands.DeleteCashExpenseCategory;

public class DeleteCashExpenseCategoryCommandHandler : IRequestHandler<DeleteCashExpenseCategoryCommand>
{
    private readonly ICashExpenseCategoryRepository _categories;
    private readonly ICurrentUserService _currentUser;

    public DeleteCashExpenseCategoryCommandHandler(ICashExpenseCategoryRepository categories, ICurrentUserService currentUser)
    {
        _categories = categories;
        _currentUser = currentUser;
    }

    public async Task Handle(DeleteCashExpenseCategoryCommand command, CancellationToken ct)
    {
        // Movements keep the name they were written with, so a category can go at any time.
        var category = await _categories.GetByIdAsync(command.Id, _currentUser.CompanyId, ct)
            ?? throw new NotFoundException("Xərc kateqoriyası tapılmadı.");
        _categories.Remove(category);
        await _categories.SaveChangesAsync(ct);
    }
}
