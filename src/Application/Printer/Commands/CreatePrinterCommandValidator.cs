using FluentValidation;

namespace Application.Printer.Commands;

public class CreatePrinterCommandValidator : AbstractValidator<CreatePrinterCommand>
{
    public CreatePrinterCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().WithMessage("Printerin adı boş ola bilməz.");
        RuleFor(x => x.Request.IpAddress).Must(PrinterAddressRule.IsValid).WithMessage(PrinterAddressRule.AddressMessage);
        RuleFor(x => x.Request.Port).InclusiveBetween(1, 65535).WithMessage(PrinterAddressRule.PortMessage);
        RuleFor(x => x.Request.Language).IsInEnum().WithMessage("Printer dili düzgün deyil.");
    }
}
