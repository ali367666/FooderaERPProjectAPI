using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreAlerts;

/// <summary>What needs attention right now, worked out from live data (nothing is stored): low stock, shifts left open, overdue debts, stuck transfers.</summary>
public record GetStoreAlertsQuery : IRequest<List<StoreAlertResponse>>;
