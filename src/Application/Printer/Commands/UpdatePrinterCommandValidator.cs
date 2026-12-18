using FluentValidation;

namespace Application.Printer.Commands;

public class UpdatePrinterCommandValidator : AbstractValidator<UpdatePrinterCommand>
{
    public UpdatePrinterCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().WithMessage("Printerin adı boş ola bilməz.");
        // A printer is reached by its network address or, with none, by its Windows name: one of the two is needed.
        RuleFor(x => x.Request.IpAddress).Must(PrinterAddressRule.IsValid).WithMessage(PrinterAddressRule.AddressMessage)
            .When(x => string.IsNullOrWhiteSpace(x.Request.WindowsName));
        RuleFor(x => x.Request.Port).InclusiveBetween(1, 65535).WithMessage(PrinterAddressRule.PortMessage)
            .When(x => string.IsNullOrWhiteSpace(x.Request.WindowsName));
        RuleFor(x => x.Request.Language).IsInEnum().WithMessage("Printer dili düzgün deyil.");
    }
}
