using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Application.StockPurchase.Dtos.Response;
using Domain.Enums;
using MediatR;

namespace Application.StockPurchase.Queries.DebtReport;

/// <param name="From">First purchase day (inclusive); null = no lower bound.</param>
/// <param name="To">Last purchase day (inclusive); null = no upper bound.</param>
/// <param name="OnlyOpen">True: only purchases that still owe something.</param>
public record GetStockPurchaseDebtReportQuery(DateTime? From, DateTime? To, int? CounterpartyId, bool OnlyOpen)
    : IRequest<StockPurchaseDebtReportResponse>;
