using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.License;

public record RegisterDeviceCommand(RegisterDeviceRequest Request, string? IpAddress = null) : IRequest<RegisterDeviceResponse>;
