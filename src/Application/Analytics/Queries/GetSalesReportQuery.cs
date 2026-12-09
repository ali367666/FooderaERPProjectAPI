using Application.Analytics.Dtos;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.Analytics.Queries;

/// <param name="RestaurantId">One branch of the company; all of them when empty.</param>
public record GetSalesReportQuery(DateTime From, DateTime To, int? RestaurantId = null) : IRequest<SalesReportResponse>;
