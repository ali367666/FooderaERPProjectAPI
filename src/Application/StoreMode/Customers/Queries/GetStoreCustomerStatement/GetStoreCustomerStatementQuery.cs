using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Customers.Queries.GetStoreCustomerStatement;

public record GetStoreCustomerStatementQuery(int CustomerId, DateTime? From, DateTime? To) : IRequest<StoreCustomerStatementResponse>;
