using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Queries.GetUpdateStatus;

public sealed record GetUpdateStatusQuery(bool FromServerComputer) : IRequest<UpdateStatusResponse>;
