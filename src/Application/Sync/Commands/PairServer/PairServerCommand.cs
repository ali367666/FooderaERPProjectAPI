using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Commands.PairServer;

public record PairServerCommand(PairServerRequest Request) : IRequest<PairServerResponse>;
