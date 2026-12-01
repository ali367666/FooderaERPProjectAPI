using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreSettlements;

/// <summary>
/// Settlements with counterparties, like the 1C report "Kontragentlərlə qarşılıqlı hesablaşma": for every customer (buyer) or supplier the debt at
/// the start of the period, how much it grew and shrank, the debt at the end, and the movements behind the numbers.
/// A positive debt is the party's natural direction: a customer owes the store, the store owes a supplier. A negative one is the other way round.
/// </summary>
public record GetStoreSettlementsQuery(string PartyType, DateTime From, DateTime To) : IRequest<StoreSettlementsResponse>;
