using Application.StoreMode.Bulk.Dtos.Request;
using Application.StoreMode.Bulk.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Bulk.Commands.MarkStoreBulkItems;

public record MarkStoreBulkItemsCommand(StoreBulkMarkRequest Request) : IRequest<List<StoreBulkResultResponse>>;
