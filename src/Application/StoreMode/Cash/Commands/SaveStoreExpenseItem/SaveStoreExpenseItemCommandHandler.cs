using Application.StoreMode.Cash.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using MediatR;

namespace Application.StoreMode.Cash.Commands.SaveStoreExpenseItem;

public class SaveStoreExpenseItemCommandHandler : StoreExpensesHandlerBase, IRequestHandler<SaveStoreExpenseItemCommand, StoreExpenseItemResponse>
{
    private readonly IStoreExpenseRepository _expenses;
    private readonly ICurrentUserService _currentUser;

    public SaveStoreExpenseItemCommandHandler(IStoreExpenseRepository expenses, ICurrentUserService currentUser)
    {
        _expenses = expenses;
        _currentUser = currentUser;
    }

    public async Task<StoreExpenseItemResponse> Handle(SaveStoreExpenseItemCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var name = command.Request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            throw new BadRequestException("Xərc maddəsinin adı yazılmalıdır.");
        if (name.Length > 100)
            throw new BadRequestException("Xərc maddəsinin adı 100 simvoldan uzun ola bilməz.");
        if (await _expenses.ItemNameExistsAsync(companyId, name, command.Id, ct))
            throw new BadRequestException("Bu adda xərc maddəsi artıq var.");

        StoreExpenseItem item;
        if (command.Id is { } id)
        {
            item = await _expenses.GetItemAsync(id, companyId, ct) ?? throw new NotFoundException("Xərc maddəsi tapılmadı.");
            item.Name = name;
            item.IsActive = command.Request.IsActive;
        }
        else
        {
            item = new StoreExpenseItem { CompanyId = companyId, Name = name, IsActive = command.Request.IsActive, CreatedByUserId = _currentUser.UserId };
            await _expenses.AddItemAsync(item, ct);
        }

        await _expenses.SaveChangesAsync(ct);
        return Map(item);
    }
}
