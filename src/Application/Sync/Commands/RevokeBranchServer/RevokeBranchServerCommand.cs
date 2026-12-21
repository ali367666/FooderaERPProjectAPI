using MediatR;

namespace Application.Sync.Commands.RevokeBranchServer;

public record RevokeBranchServerCommand(int Id) : IRequest;
