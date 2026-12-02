using Application.Common.Interfaces.Abstracts.Repositories;
using Application.PlatformContacts.Dtos.Response;
using AutoMapper;
using MediatR;

namespace Application.PlatformContacts.Queries.GetPlatformContact;

public class GetPlatformContactQueryHandler : IRequestHandler<GetPlatformContactQuery, PlatformContactResponse?>
{
    private readonly IPlatformContactRepository _repository;
    private readonly IMapper _mapper;

    public GetPlatformContactQueryHandler(IPlatformContactRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<PlatformContactResponse?> Handle(GetPlatformContactQuery query, CancellationToken ct)
    {
        var contact = await _repository.GetAsync(ct);
        return contact is null ? null : _mapper.Map<PlatformContactResponse>(contact);
    }
}
