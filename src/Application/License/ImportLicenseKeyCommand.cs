using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.License;

/// <param name="IpAddress">Set when a person types the key; the background refresh from the cloud is not limited.</param>
public record ImportLicenseKeyCommand(ImportLicenseKeyRequest Request, string? IpAddress = null) : IRequest<LicenseStatusResponse>;
