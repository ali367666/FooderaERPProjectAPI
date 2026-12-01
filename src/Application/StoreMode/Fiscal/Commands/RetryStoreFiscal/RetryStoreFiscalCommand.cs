using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Fiscal.Commands.RetryStoreFiscal;

/// <summary>Sends a sale to the fiscal device again after a failure.</summary>
public record RetryStoreFiscalCommand(int SaleId) : IRequest<StoreSaleResponse>;
