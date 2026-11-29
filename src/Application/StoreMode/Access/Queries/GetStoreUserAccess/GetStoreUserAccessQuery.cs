using Application.StoreMode.Access.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Access.Queries.GetStoreUserAccess;

public record GetStoreUserAccessQuery(int UserId) : IRequest<StoreUserAccessResponse>;
