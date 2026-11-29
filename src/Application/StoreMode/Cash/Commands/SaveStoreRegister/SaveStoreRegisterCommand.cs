using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Commands.SaveStoreRegister;

public record SaveStoreRegisterCommand(int? Id, SaveStoreCashRegisterRequest Request) : IRequest<StoreCashRegisterResponse>;
