using FluentValidation;

namespace Application.Orders.Commands.EmailReceipt;

public class SendReceiptEmailCommandValidator : AbstractValidator<SendReceiptEmailCommand>
{
    public SendReceiptEmailCommandValidator()
    {
        RuleFor(x => x.Request.Email)
            .NotEmpty().WithMessage("E-poçt ünvanını yazın.")
            .EmailAddress().WithMessage("E-poçt ünvanı yanlışdır.")
            .MaximumLength(256).WithMessage("E-poçt ünvanı çox uzundur.");
    }
}
