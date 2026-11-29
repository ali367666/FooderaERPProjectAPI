using Application.CashMovement.Dtos.Response;
using Application.CashMovement.Dtos.Request;
using Application.CashMovement.Queries.GetCashExpenseCategories;
using Application.CashMovement.Queries.GetCashDeskSummary;
using Application.CashMovement.Commands.UploadCashAttachment;
using Application.CashMovement.Commands.DeleteCashExpenseCategory;
using Application.CashMovement.Commands.CreateCashExpenseCategory;
using Application.CashMovement.Commands;
using Application.CashMovement.Dtos;
using Application.CashMovement.Queries;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class CashMovementsController : ControllerBase
{
    private static readonly Dictionary<string, string> AttachmentExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["application/pdf"] = ".pdf"
    };

    private const long MaxAttachmentBytes = 5 * 1024 * 1024;

    private readonly IMediator _mediator;

    public CashMovementsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [Authorize(Policy = AppPermissions.CashRegisterView)]
    [HttpGet]
    public async Task<ActionResult<List<CashMovementResponse>>> GetAll(
        [FromQuery] int restaurantId, [FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        var result = await _mediator.Send(new GetAllCashMovementsQuery(restaurantId, from, to));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.CashRegisterManage)]
    [HttpPost]
    public async Task<ActionResult<CashMovementResponse>> Create([FromBody] CreateCashMovementRequest request)
    {
        var result = await _mediator.Send(new CreateCashMovementCommand(request));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.CashRegisterView)]
    [HttpGet("summary")]
    public async Task<ActionResult<CashDeskSummary>> Summary([FromQuery] int restaurantId, CancellationToken ct)
        => Ok(await _mediator.Send(new GetCashDeskSummaryQuery(restaurantId), ct));

    [Authorize(Policy = AppPermissions.CashRegisterView)]
    [HttpGet("categories")]
    public async Task<ActionResult<List<CashExpenseCategoryResponse>>> Categories(CancellationToken ct)
        => Ok(await _mediator.Send(new GetCashExpenseCategoriesQuery(), ct));

    [Authorize(Policy = AppPermissions.CashRegisterManage)]
    [HttpPost("categories")]
    public async Task<ActionResult<CashExpenseCategoryResponse>> AddCategory(
        [FromBody] SaveCashExpenseCategoryRequest request, CancellationToken ct)
        => Ok(await _mediator.Send(new CreateCashExpenseCategoryCommand(request), ct));

    [Authorize(Policy = AppPermissions.CashRegisterManage)]
    [HttpDelete("categories/{id:int}")]
    public async Task<IActionResult> DeleteCategory(int id, CancellationToken ct)
    {
        await _mediator.Send(new DeleteCashExpenseCategoryCommand(id), ct);
        return NoContent();
    }

    /// <summary>Stores the receipt / document of a movement and returns its address, to be sent as attachmentUrl.</summary>
    [Authorize(Policy = AppPermissions.CashRegisterManage)]
    [HttpPost("attachment")]
    public async Task<IActionResult> Attachment(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { success = false, message = "Fayl seçilməyib." });
        if (file.Length > MaxAttachmentBytes)
            return BadRequest(new { success = false, message = "Fayl 5MB-dan böyük ola bilməz." });
        if (!AttachmentExtensions.TryGetValue(file.ContentType, out var extension))
            return BadRequest(new { success = false, message = "Yalnız JPG, PNG, WEBP və ya PDF qəbul olunur." });

        await using var stream = file.OpenReadStream();
        var url = await _mediator.Send(new UploadCashAttachmentCommand(stream, extension, file.ContentType), ct);
        return Ok(new { success = true, data = new { url } });
    }
}
