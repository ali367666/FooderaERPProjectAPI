using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Customers.Commands.AdjustStoreBonus;

public record AdjustStoreBonusCommand(AdjustStoreBonusRequest Request) : IRequest<StoreCustomerResponse>;
