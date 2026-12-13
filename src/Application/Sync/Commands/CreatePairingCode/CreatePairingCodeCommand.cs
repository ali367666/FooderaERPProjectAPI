using Application.Sync.Dtos.Request;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Commands.CreatePairingCode;

public record CreatePairingCodeCommand(CreatePairingCodeRequest Request) : IRequest<PairingCodeResponse>;
