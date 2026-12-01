using Application.StoreMode.Access.Dtos.Request;
using Application.StoreMode.Access.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Access.Commands.SaveStoreUserAccess;

public record SaveStoreUserAccessCommand(int UserId, SaveStoreUserAccessRequest Request) : IRequest<StoreUserAccessResponse>;
