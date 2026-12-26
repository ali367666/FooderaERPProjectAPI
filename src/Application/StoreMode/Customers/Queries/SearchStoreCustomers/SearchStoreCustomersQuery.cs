using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Customers.Queries.SearchStoreCustomers;

public record SearchStoreCustomersQuery(string? Term, bool IncludeInactive, bool NewestFirst = false) : IRequest<List<StoreCustomerResponse>>;
