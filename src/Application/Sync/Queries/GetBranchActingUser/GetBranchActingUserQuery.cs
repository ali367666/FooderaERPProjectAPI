using System.Security.Claims;
using MediatR;

namespace Application.Sync.Queries.GetBranchActingUser;

/// <summary>Cloud: the account in whose name a restaurant's server asks for a change.</summary>
public record GetBranchActingUserQuery(string Token, int UserId, string SchemaVersion) : IRequest<List<Claim>>;
