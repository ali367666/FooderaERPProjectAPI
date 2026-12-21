using Application.RestaurantSection.Dtos;
using MediatR;

namespace Application.RestaurantSection.Commands;

/// <summary>Sets how big the tables of a hall are drawn on the POS; a null size fits every table on the screen.</summary>
public record SetRestaurantSectionPosTileSizeCommand(int Id, decimal? Size) : IRequest<RestaurantSectionResponse>;
