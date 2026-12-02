using Application.StoreMode.Bulk.Dtos.Request;
using Application.StoreMode.Bulk.Models;
using MediatR;

namespace Application.StoreMode.Bulk.Queries.SearchStoreBulkItems;

public record SearchStoreBulkItemsQuery(StoreBulkSearchRequest Request) : IRequest<List<StoreBulkRecord>>;
