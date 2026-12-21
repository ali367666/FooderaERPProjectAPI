using Application.RestaurantSection.Dtos;
using MediatR;

namespace Application.RestaurantSection.Commands;

/// <summary>Sets how big the tables are drawn in the POS's "Hamısı" view of a branch; a null size fits them all on the screen.</summary>
public record SetPosAllHallsTileSizeCommand(int RestaurantId, decimal? Size) : IRequest<PosAllHallsTileSizeDto>;
