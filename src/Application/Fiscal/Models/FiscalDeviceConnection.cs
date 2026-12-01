using Domain.Enums;

namespace Application.Fiscal.Models;

/// <summary>The registered device of a branch, as its adapter needs it.</summary>
public sealed record FiscalDeviceConnection(
    int DeviceId, string Name, FiscalDeviceProvider Provider, string? ConnectionInfo, string? Settings = null);
