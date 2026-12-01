using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Customers.Queries.FindStoreCustomer;

/// <summary>The till's customer lookup: by code or phone (or the only name match).</summary>
public record FindStoreCustomerQuery(string Term) : IRequest<StoreCustomerResponse>;
