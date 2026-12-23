using Application.UserCodes.Dtos.Response;
using MediatR;

namespace Application.UserCodes.Queries.GetUserCode;

/// <summary>Null when there is no such account, or the caller may not manage it.</summary>
public sealed record GetUserCodeQuery(int UserId) : IRequest<UserCodeResponse?>;
