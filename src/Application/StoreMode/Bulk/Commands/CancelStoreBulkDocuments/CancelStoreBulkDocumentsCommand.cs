using Application.StoreMode.Bulk.Dtos.Request;
using Application.StoreMode.Bulk.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Bulk.Commands.CancelStoreBulkDocuments;

public record CancelStoreBulkDocumentsCommand(StoreBulkCancelRequest Request) : IRequest<List<StoreBulkResultResponse>>;
