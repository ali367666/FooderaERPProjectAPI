using MediatR;

namespace Application.Auth.Probe;

/// <summary>A request in an anonymous module (login, QR menu), for the tenant guard test.</summary>
public record LoginProbe(int RestaurantId) : IRequest<string>;
