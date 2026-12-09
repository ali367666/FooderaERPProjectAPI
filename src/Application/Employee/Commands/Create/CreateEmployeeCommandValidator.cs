using FluentValidation;

namespace Application.Employees.Commands.Create;

public class CreateEmployeeCommandValidator : AbstractValidator<CreateEmployeeCommand>
{
    public CreateEmployeeCommandValidator()
    {
        // The name is one field now: a last name is optional, the first word is enough.
        RuleFor(x => x.Request.FirstName).NotEmpty().WithMessage("Ad və soyad mütləqdir.").MaximumLength(100);
        RuleFor(x => x.Request.LastName).MaximumLength(100);

        // 0 = no department chosen: allowed only for a company without the Departments module (the handler refuses it otherwise).
        RuleFor(x => x.Request.DepartmentId).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Request).Must(r => r.PositionId > 0 || r.RoleId is > 0)
            .WithMessage("Vəzifə (rol) seçin.");

        RuleFor(x => x.Request.HireDate)
            .LessThanOrEqualTo(DateTime.UtcNow)
            .WithMessage("İşə qəbul tarixi gələcəkdə ola bilməz.");
    }
}