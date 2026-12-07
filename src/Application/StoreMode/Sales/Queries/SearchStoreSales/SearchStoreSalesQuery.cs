using Application.StoreMode.Dtos.Response;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Sales.Queries.SearchStoreSales;

public record SearchStoreSalesQuery(
    DateTime? From, DateTime? To, int? ShiftId, StoreSaleStatus? Status, string? DocumentNo, int Page, int PageSize, int? RestaurantId = null)
    : IRequest<StoreSalePageResponse>;
