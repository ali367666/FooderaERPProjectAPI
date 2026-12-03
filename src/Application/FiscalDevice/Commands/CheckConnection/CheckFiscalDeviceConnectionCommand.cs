using Application.FiscalDevice.Dtos;
using MediatR;

namespace Application.FiscalDevice.Commands.CheckConnection;

public record CheckFiscalDeviceConnectionCommand(int Id) : IRequest<FiscalDeviceCheckResponse>;
