using Application.StoreMode.Catalog.Dtos.Request;
using Application.StoreMode.Catalog.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Catalog.Commands.SetStoreProductsBonus;

/// <summary>Switches bonus on or off for many products at once.</summary>
public record SetStoreProductsBonusCommand(SetStoreProductsBonusRequest Request) : IRequest<SetStoreProductsBonusResponse>;
