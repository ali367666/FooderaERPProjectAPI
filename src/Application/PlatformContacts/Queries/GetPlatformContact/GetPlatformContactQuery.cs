using Application.PlatformContacts.Dtos.Response;
using MediatR;

namespace Application.PlatformContacts.Queries.GetPlatformContact;

/// <summary>Null while the SuperAdmin has not entered the contacts yet.</summary>
public record GetPlatformContactQuery : IRequest<PlatformContactResponse?>;
