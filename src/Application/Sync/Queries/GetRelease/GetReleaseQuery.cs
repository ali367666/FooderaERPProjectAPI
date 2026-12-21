using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Queries.GetRelease;

public record GetReleaseQuery(string Token) : IRequest<ReleaseResponse>;
