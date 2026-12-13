using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Queries.GetBranchLicense;

public record GetBranchLicenseQuery(string Token) : IRequest<BranchLicenseResponse>;
