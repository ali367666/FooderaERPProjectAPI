using FluentValidation;

namespace Application.Positions.Queries.GetById;

public class GetPositionByIdQueryValidator : AbstractValidator<GetPositionByIdQuery>
{
    public GetPositionByIdQueryValidator()
    {
        RuleFor(x => x.Id)
            .GreaterThan(0)
            .WithMessage("Qeyd düzgün seçilməyib.");
    }
}