using Application.ScaleDevice.Dtos;
using MediatR;

namespace Application.ScaleDevice.Commands.ReadWeight;

public record ReadScaleWeightCommand(int Id) : IRequest<ScaleWeightResponse>;
