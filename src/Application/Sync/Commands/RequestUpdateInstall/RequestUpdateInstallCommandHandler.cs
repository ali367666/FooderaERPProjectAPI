using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using MediatR;

namespace Application.Sync.Commands.RequestUpdateInstall;

public class RequestUpdateInstallCommandHandler : IRequestHandler<RequestUpdateInstallCommand>
{
    private readonly IDeploymentInfo _deployment;
    private readonly IUpdateInbox _inbox;
    private readonly IShiftRepository _shifts;

    public RequestUpdateInstallCommandHandler(IDeploymentInfo deployment, IUpdateInbox inbox, IShiftRepository shifts)
    {
        _deployment = deployment;
        _inbox = inbox;
        _shifts = shifts;
    }

    public async Task Handle(RequestUpdateInstallCommand request, CancellationToken cancellationToken)
    {
        if (!_deployment.IsLocal || !_inbox.IsEnabled || _inbox.ReadStatus().AvailableVersion is null)
            throw new BadRequestException("Quraşdırılacaq yeni versiya yoxdur.");
        if (!request.FromServerComputer)
            throw new BadRequestException("Yeniləmə yalnız server kompüterindən başladılır.");
        // The program stops for some minutes: not in the middle of a shift.
        if (await _shifts.AnyOpenAsync(cancellationToken))
            throw new BadRequestException("Açıq növbə var. Əvvəl növbəni bağlayın, sonra yeniləyin.");

        _inbox.RequestInstall();
    }
}
