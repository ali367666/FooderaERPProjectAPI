using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Customers.Queries.SearchStoreCustomers;

public record SearchStoreCustomersQuery(string? Term, bool IncludeInactive) : IRequest<List<StoreCustomerResponse>>;
