using MediatR;

namespace Application.CashMovement.Commands.UploadCashAttachment;

/// <summary>Returns the address of the stored file.</summary>
public record UploadCashAttachmentCommand(Stream Content, string Extension, string ContentType) : IRequest<string>;
