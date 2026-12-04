using Application.Common.Responce;
using MediatR;

namespace Application.Restaurant.Commands.SetHeadOffice;

/// <summary>Makes this seat the company's head office; the one that was before stops being it.</summary>
public record SetHeadOfficeCommand(int RestaurantId) : IRequest<BaseResponse>;
