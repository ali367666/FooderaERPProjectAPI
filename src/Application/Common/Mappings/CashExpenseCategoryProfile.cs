using Application.CashMovement.Dtos.Response;
using AutoMapper;
using Domain.Entities;

namespace Application.Common.Mappings;

public class CashExpenseCategoryProfile : Profile
{
    public CashExpenseCategoryProfile()
    {
        CreateMap<CashExpenseCategory, CashExpenseCategoryResponse>();
    }
}
