using Application.CompanyEmail.Dtos.Response;
using AutoMapper;
using Domain.Entities;

namespace Application.Common.Mappings;

public class CompanyEmailSettingsProfile : Profile
{
    public CompanyEmailSettingsProfile()
    {
        CreateMap<CompanyEmailSettings, CompanyEmailSettingsDto>()
            .ForMember(dest => dest.IsConfigured, opt => opt.MapFrom(_ => true));
    }
}
