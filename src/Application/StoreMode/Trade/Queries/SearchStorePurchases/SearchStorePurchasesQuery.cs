using Application.StoreMode.Dtos.Response;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Trade.Queries.SearchStorePurchases;

public record SearchStorePurchasesQuery(
    int? SupplierId, StorePurchaseStatus? Status, DateTime? From, DateTime? To, string? Term, int Page, int PageSize)
    : IRequest<StorePurchasePageResponse>;
