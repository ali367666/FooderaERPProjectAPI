using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Queries.GetBranchServers;

public record GetBranchServersQuery(int CompanyId) : IRequest<List<BranchServerResponse>>;
