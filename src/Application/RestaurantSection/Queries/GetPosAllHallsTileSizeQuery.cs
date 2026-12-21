using Application.RestaurantSection.Dtos;
using MediatR;

namespace Application.RestaurantSection.Queries;

public record GetPosAllHallsTileSizeQuery(int RestaurantId) : IRequest<PosAllHallsTileSizeDto>;
