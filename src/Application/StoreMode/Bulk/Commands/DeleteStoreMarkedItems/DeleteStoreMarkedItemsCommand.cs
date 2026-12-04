using Application.StoreMode.Bulk.Dtos.Request;
using Application.StoreMode.Bulk.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Bulk.Commands.DeleteStoreMarkedItems;

public record DeleteStoreMarkedItemsCommand(StoreBulkDeleteRequest Request) : IRequest<List<StoreBulkResultResponse>>;
