using Application.StoreMode.Cash.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Queries.GetStoreShiftDocument;

/// <summary>
/// The shift document (növbə sənədi): one shift as a document with everything that happened in it - what was sold and how many,
/// every sale, cancelled sale, return, cash movement and manager approval (removed cart lines, discounts, price changes).
/// </summary>
public record GetStoreShiftDocumentQuery(int ShiftId) : IRequest<StoreShiftDocumentResponse>;
