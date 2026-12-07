using FluentValidation;

namespace Application.Counterparty.Commands.PayCounterpartyDebt;

public class PayCounterpartyDebtCommandValidator : AbstractValidator<PayCounterpartyDebtCommand>
{
    public PayCounterpartyDebtCommandValidator()
    {
        RuleFor(x => x.Request.Amount)
            .GreaterThan(0).WithMessage("Ödənilən məbləğ 0-dan böyük olmalıdır.");
    }
}
