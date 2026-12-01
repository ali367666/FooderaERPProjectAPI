using Application.StoreMode.Cash.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Queries.GetStoreExpenseItems;

// ---- Queries and commands ------------------------------------------------------------------

public record GetStoreExpenseItemsQuery(bool IncludeInactive) : IRequest<List<StoreExpenseItemResponse>>;
