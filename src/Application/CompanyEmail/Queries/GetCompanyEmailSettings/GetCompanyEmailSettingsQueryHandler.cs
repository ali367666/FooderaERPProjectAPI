using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.CompanyEmail.Dtos.Response;
using AutoMapper;
using MediatR;

namespace Application.CompanyEmail.Queries.GetCompanyEmailSettings;

public class GetCompanyEmailSettingsQueryHandler : IRequestHandler<GetCompanyEmailSettingsQuery, CompanyEmailSettingsDto>
{
    private readonly ICompanyEmailSettingsRepository _repository;
    private readonly IMapper _mapper;
    private readonly ICurrentUserService _currentUser;

    public GetCompanyEmailSettingsQueryHandler(
        ICompanyEmailSettingsRepository repository, IMapper mapper, ICurrentUserService currentUser)
    {
        _repository = repository;
        _mapper = mapper;
        _currentUser = currentUser;
    }

    public async Task<CompanyEmailSettingsDto> Handle(GetCompanyEmailSettingsQuery query, CancellationToken ct)
    {
        var settings = await _repository.GetByCompanyIdAsync(_currentUser.CompanyId, ct);
        return settings is null ? new CompanyEmailSettingsDto() : _mapper.Map<CompanyEmailSettingsDto>(settings);
    }
}
