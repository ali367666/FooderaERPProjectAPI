using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using MediatR;

namespace Application.Restaurant.Commands.SetHeadOffice;

public class SetHeadOfficeCommandHandler : IRequestHandler<SetHeadOfficeCommand, BaseResponse>
{
    private readonly IRestaurantRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public SetHeadOfficeCommandHandler(IRestaurantRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<BaseResponse> Handle(SetHeadOfficeCommand request, CancellationToken ct)
    {
        var restaurant = await _repository.GetByIdAsync(request.RestaurantId, ct);
        if (restaurant is null || !_currentUser.CanAccessCompany(restaurant.CompanyId))
            return BaseResponse.Fail("Filial tapılmadı.");
        if (!restaurant.IsActive)
            return BaseResponse.Fail("Passiv filial baş ofis ola bilməz.");

        await _repository.SetHeadOfficeAsync(restaurant.CompanyId, restaurant.Id, ct);
        return BaseResponse.Ok("Baş ofis dəyişdirildi.");
    }
}
