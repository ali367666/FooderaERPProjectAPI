using Application.Common.Interfaces.Abstracts.İnterfaces;
using MediatR;

namespace Application.CashMovement.Commands.UploadCashAttachment;

public class UploadCashAttachmentCommandHandler : IRequestHandler<UploadCashAttachmentCommand, string>
{
    private readonly IFileStorageService _files;

    public UploadCashAttachmentCommandHandler(IFileStorageService files)
    {
        _files = files;
    }

    public Task<string> Handle(UploadCashAttachmentCommand command, CancellationToken ct)
        => _files.UploadAsync(command.Content, "cash" + command.Extension, command.ContentType, ct);
}
