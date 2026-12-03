using Application.PlatformContacts.Dtos.Response;
using AutoMapper;
using Domain.Entities;

namespace Application.PlatformContacts.Mappings;

public class PlatformContactProfile : Profile
{
    public PlatformContactProfile()
    {
        CreateMap<PlatformContact, PlatformContactResponse>();
    }
}
