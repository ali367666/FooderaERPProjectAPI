using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using MediatR;

namespace Application.StoreMode.Catalog.Commands.SaveStoreCategory;

public class SaveStoreCategoryCommandHandler : StoreCategoryHandlerBase, IRequestHandler<SaveStoreCategoryCommand, StoreCategoryResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public SaveStoreCategoryCommandHandler(IStoreRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<StoreCategoryResponse> Handle(SaveStoreCategoryCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new BadRequestException("Kateqoriya adı boş ola bilməz.");

        if (dto.ParentCategoryId is { } parentId)
        {
            if (parentId == command.Id)
                throw new BadRequestException("Kateqoriya özünün alt kateqoriyası ola bilməz.");
            if (await _repository.GetCategoryAsync(parentId, companyId, ct) is null)
                throw new BadRequestException("Ana kateqoriya tapılmadı.");
        }

        StoreCategory category;
        if (command.Id is { } id)
        {
            category = await _repository.GetCategoryAsync(id, companyId, ct)
                ?? throw new NotFoundException("Kateqoriya tapılmadı.");
        }
        else
        {
            category = new StoreCategory { CompanyId = companyId, CreatedByUserId = _currentUser.UserId };
            await _repository.AddCategoryAsync(category, ct);
        }

        category.Name = dto.Name.Trim();
        category.ParentCategoryId = dto.ParentCategoryId;
        category.IsActive = dto.IsActive;
        category.EarnsBonus = dto.EarnsBonus;
        await _repository.SaveChangesAsync(ct);
        return Map(category);
    }
}
