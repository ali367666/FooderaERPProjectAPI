using Application.StoreMode.Bulk.Commands.CancelStoreBulkDocuments;
using Application.StoreMode.Bulk.Commands.DeleteStoreMarkedItems;
using Application.StoreMode.Bulk.Commands.MarkStoreBulkItems;
using Application.StoreMode.Bulk.Dtos.Request;
using Application.StoreMode.Bulk.Dtos.Response;
using Application.StoreMode.Bulk.Models;
using Application.StoreMode.Bulk.Queries.SearchStoreBulkItems;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>Bulk processing of the store's catalogs and documents.</summary>
[ApiController]
[Authorize]
[Route("api/store/bulk")]
public class StoreBulkController : ControllerBase
{
    private readonly IMediator _mediator;

    public StoreBulkController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [Authorize(Policy = AppPermissions.StoreBulkView)]
    [HttpPost("search")]
    public async Task<ActionResult<List<StoreBulkRecord>>> Search(
        [FromBody] StoreBulkSearchRequest request, CancellationToken ct) =>
        Ok(await _mediator.Send(new SearchStoreBulkItemsQuery(request), ct));

    [Authorize(Policy = AppPermissions.StoreBulkView)]
    [HttpPost("mark")]
    public async Task<ActionResult<List<StoreBulkResultResponse>>> Mark(
        [FromBody] StoreBulkMarkRequest request, CancellationToken ct) =>
        Ok(await _mediator.Send(new MarkStoreBulkItemsCommand(request), ct));

    /// <summary>Each document is cancelled under its own page's permission and rules.</summary>
    [Authorize(Policy = AppPermissions.StoreBulkView)]
    [HttpPost("cancel")]
    public async Task<ActionResult<List<StoreBulkResultResponse>>> Cancel(
        [FromBody] StoreBulkCancelRequest request, CancellationToken ct) =>
        Ok(await _mediator.Send(new CancelStoreBulkDocumentsCommand(request), ct));

    /// <summary>Removes marked objects from the database for good.</summary>
    [Authorize(Policy = AppPermissions.StoreBulkDelete)]
    [HttpPost("delete")]
    public async Task<ActionResult<List<StoreBulkResultResponse>>> Delete(
        [FromBody] StoreBulkDeleteRequest request, CancellationToken ct) =>
        Ok(await _mediator.Send(new DeleteStoreMarkedItemsCommand(request), ct));
}
