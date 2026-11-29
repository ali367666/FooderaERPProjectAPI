using Application.Orders.Dtos.Response;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Application.Reports.Dtos;
using Domain.Enums;
using MediatR;

namespace Application.Orders.Queries.Receipts;

/// <summary>
/// The old receipts of the POS: paid orders of a period - today, this week, this month, a date range or one date.
/// The days follow the company's business day (midnight when it works by the day, 06:00 in shifts).
/// </summary>
/// <remarks>
/// <paramref name="FromTime"/> / <paramref name="ToTime"/> (or a time carried by <paramref name="From"/> / <paramref name="To"/>) narrow the days to
/// a time range: from FromTime on the first day to the end of the ToTime minute on the last day.
/// </remarks>
public record GetReceiptsQuery(
    ReportPeriod? Period, DateTime? From, DateTime? To, int? RestaurantId, TimeSpan? FromTime = null, TimeSpan? ToTime = null) : IRequest<ReceiptListResponse>;
