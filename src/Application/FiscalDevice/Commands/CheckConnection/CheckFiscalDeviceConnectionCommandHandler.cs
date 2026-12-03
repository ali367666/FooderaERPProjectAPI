using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.FiscalDevice.Dtos;
using MediatR;

namespace Application.FiscalDevice.Commands.CheckConnection;

public class CheckFiscalDeviceConnectionCommandHandler
    : IRequestHandler<CheckFiscalDeviceConnectionCommand, FiscalDeviceCheckResponse>
{
    private readonly IFiscalDeviceRepository _repository;
    private readonly IFiscalGateway _gateway;
    private readonly ICurrentUserService _currentUserService;

    public CheckFiscalDeviceConnectionCommandHandler(
        IFiscalDeviceRepository repository, IFiscalGateway gateway, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _gateway = gateway;
        _currentUserService = currentUserService;
    }

    public async Task<FiscalDeviceCheckResponse> Handle(
        CheckFiscalDeviceConnectionCommand request, CancellationToken cancellationToken)
    {
        var device = await _repository.GetByIdAsync(request.Id, _currentUserService.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Fiskal cihaz tapılmadı.");

        var result = await _gateway.CheckConnectionAsync(device, cancellationToken);

        return new FiscalDeviceCheckResponse
        {
            Connected = result.IsConfirmed,
            Status = result.Status,
            Message = result.IsConfirmed ? "Cihazla bağlantı var." : result.Error
        };
    }
}
