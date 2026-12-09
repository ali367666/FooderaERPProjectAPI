using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.MenuItems.Queries.GetSetComponents;

public class GetMenuItemSetComponentsQueryHandler : IRequestHandler<GetMenuItemSetComponentsQuery, List<SetComponentResponse>>
{
    private readonly IMenuItemSetComponentRepository _repository;
    private readonly IMenuItemRepository _menuItems;
    private readonly ICurrentUserService _currentUser;

    public GetMenuItemSetComponentsQueryHandler(
        IMenuItemSetComponentRepository repository, IMenuItemRepository menuItems, ICurrentUserService currentUser)
    {
        _repository = repository;
        _menuItems = menuItems;
        _currentUser = currentUser;
    }

    public async Task<List<SetComponentResponse>> Handle(GetMenuItemSetComponentsQuery request, CancellationToken cancellationToken)
    {
        // an id from another company must look like a missing item; the platform SuperAdmin sees every company
        if (!_currentUser.IsSuperAdmin && await _menuItems.GetByIdAsync(request.SetMenuItemId, _currentUser.CompanyId, cancellationToken) is null)
            throw new NotFoundException("Menyu elementi tapılmadı.");

        var components = await _repository.GetBySetMenuItemIdAsync(request.SetMenuItemId, cancellationToken);
        return components.Select(c => new SetComponentResponse
        {
            ComponentMenuItemId = c.ComponentMenuItemId,
            ComponentMenuItemName = c.ComponentMenuItem.Name,
            Quantity = c.Quantity,
            Limit = c.Limit,
            ComponentCategoryId = c.ComponentMenuItem.MenuCategoryId,
            CategoryMaxPick = c.CategoryMaxPick
        }).ToList();
    }
}
