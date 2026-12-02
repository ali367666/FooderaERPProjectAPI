using Application.PlatformContacts.Dtos.Request;
using Application.PlatformContacts.Dtos.Response;
using MediatR;

namespace Application.PlatformContacts.Commands.SavePlatformContact;

public record SavePlatformContactCommand(SavePlatformContactRequest Request) : IRequest<PlatformContactResponse>;
