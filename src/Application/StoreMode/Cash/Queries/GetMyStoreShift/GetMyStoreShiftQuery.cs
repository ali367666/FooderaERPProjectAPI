using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Queries.GetMyStoreShift;

/// <summary>The current user's open shift, or null when they have none.</summary>
public record GetMyStoreShiftQuery : IRequest<StoreShiftResponse?>;
