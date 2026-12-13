using MediatR;

namespace Application.Sync.Queries.GetReleasePackage;

public record GetReleasePackageQuery(string Token) : IRequest<Stream>;
