using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.PlatformContacts.Dtos.Response;
using AutoMapper;
using Domain.Entities;
using MediatR;

namespace Application.PlatformContacts.Commands.SavePlatformContact;

public class SavePlatformContactCommandHandler : IRequestHandler<SavePlatformContactCommand, PlatformContactResponse>
{
    private readonly IPlatformContactRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IMapper _mapper;

    public SavePlatformContactCommandHandler(IPlatformContactRepository repository, ICurrentUserService currentUser, IMapper mapper)
    {
        _repository = repository;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    public async Task<PlatformContactResponse> Handle(SavePlatformContactCommand command, CancellationToken ct)
    {
        if (!_currentUser.IsSuperAdmin)
            throw new BadRequestException("Əlaqə məlumatlarını yalnız SuperAdmin dəyişə bilər.");

        var contact = await _repository.GetAsync(ct);
        if (contact is null)
        {
            contact = new PlatformContact();
            await _repository.AddAsync(contact, ct);
        }
        else
        {
            contact.LastModifiedAtUtc = DateTime.UtcNow;
        }

        var request = command.Request;
        contact.Name = request.Name.Trim();
        contact.LogoUrl = Clean(request.LogoUrl);
        contact.Phone = Clean(request.Phone);
        contact.SecondPhone = Clean(request.SecondPhone);
        contact.WhatsApp = Clean(request.WhatsApp);
        contact.Email = Clean(request.Email);
        contact.Website = Clean(request.Website);
        contact.Address = Clean(request.Address);
        contact.WorkHours = Clean(request.WorkHours);

        await _repository.SaveChangesAsync(ct);
        return _mapper.Map<PlatformContactResponse>(contact);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
