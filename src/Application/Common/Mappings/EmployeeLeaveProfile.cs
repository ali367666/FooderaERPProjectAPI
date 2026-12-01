using Application.EmployeeLeaves.Dtos.Response;
using AutoMapper;
using Domain.Entities;

namespace Application.Common.Mappings;

public class EmployeeLeaveProfile : Profile
{
    public EmployeeLeaveProfile()
    {
        CreateMap<EmployeeLeave, EmployeeLeaveResponse>()
            .ForCtorParam(nameof(EmployeeLeaveResponse.EmployeeName),
                opt => opt.MapFrom(src => (src.Employee.FirstName + " " + src.Employee.LastName).Trim()));
    }
}
