using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Queries.GetSnapshot;

public record GetSnapshotQuery(string Token, SnapshotRequest Request) : IRequest<SnapshotResponse>;
