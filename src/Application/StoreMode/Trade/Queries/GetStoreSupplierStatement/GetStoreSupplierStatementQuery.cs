using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Trade.Queries.GetStoreSupplierStatement;

public record GetStoreSupplierStatementQuery(int SupplierId, DateTime? From, DateTime? To) : IRequest<StoreSupplierStatementResponse>;
