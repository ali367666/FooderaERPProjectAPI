using Application.Common.Interfaces;
using Application.Common.Responce;
using Application.IdentityAdmin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Domain.Constants;

namespace API.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly IIdentityAdminService _identityAdminService;

    public UsersController(IIdentityAdminService identityAdminService)
    {
        _identityAdminService = identityAdminService;
    }

    /// <summary>What the person's roles give, and the permissions added or taken away for this person only.</summary>
    [Authorize(Policy = AppPermissions.UserView)]
    [HttpGet("{id:int}/permissions")]
    public async Task<IActionResult> GetPermissions([FromRoute] int id, CancellationToken cancellationToken)
    {
        var result = await _identityAdminService.GetUserPermissionsAsync(id, cancellationToken);
        if (result is null)
            return NotFound(BaseResponse.Fail("İstifadəçi tapılmadı."));
        return Ok(BaseResponse<UserPermissionsDto>.Ok(result, "İstifadəçinin icazələri yükləndi."));
    }

    [Authorize(Policy = AppPermissions.UserRoleManage)]
    [HttpPut("{id:int}/permissions")]
    public async Task<IActionResult> UpdatePermissions(
        [FromRoute] int id,
        [FromBody] UpdateUserPermissionsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _identityAdminService.UpdateUserPermissionsAsync(id, request, cancellationToken);
        if (!result.Ok)
            return BadRequest(BaseResponse.Fail(result.Error ?? "İcazələr yenilənmədi."));
        return Ok(BaseResponse.Ok("İstifadəçinin icazələri yeniləndi."));
    }

    [Authorize(Policy = AppPermissions.UserView)]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int? companyId, CancellationToken cancellationToken)
    {
        var list = await _identityAdminService.GetUsersAsync(companyId, cancellationToken);
        return Ok(BaseResponse<List<UserListItemDto>>.Ok(list, "İstifadəçilər yükləndi."));
    }

    [Authorize(Policy = AppPermissions.UserView)]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById([FromRoute] int id, CancellationToken cancellationToken)
    {
        var user = await _identityAdminService.GetUserByIdAsync(id, cancellationToken);
        if (user is null)
            return NotFound(BaseResponse<UserDetailDto>.Fail("İstifadəçi tapılmadı."));
        return Ok(BaseResponse<UserDetailDto>.Ok(user));
    }

    [Authorize(Policy = AppPermissions.UserCreate)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateUserAdminRequest request, CancellationToken cancellationToken)
    {
        var result = await _identityAdminService.CreateUserAsync(request, cancellationToken);
        if (!result.Ok)
        {
            if (result.FieldErrors is { Count: > 0 })
                return BadRequest(new { success = false, message = result.Error, errors = result.FieldErrors });
            return BadRequest(BaseResponse.Fail(result.Error ?? "İstifadəçi yaradılmadı."));
        }

        return Ok(BaseResponse<int>.Ok(result.UserId!.Value, "İstifadəçi yaradıldı."));
    }

    [Authorize(Policy = AppPermissions.UserUpdate)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update([FromRoute] int id, [FromBody] UpdateUserAdminRequest request, CancellationToken cancellationToken)
    {
        var result = await _identityAdminService.UpdateUserAsync(id, request, cancellationToken);
        if (!result.Ok)
        {
            if (result.FieldErrors is { Count: > 0 })
                return BadRequest(new { success = false, message = result.Error, errors = result.FieldErrors });
            return BadRequest(BaseResponse.Fail(result.Error ?? "İstifadəçi yenilənmədi."));
        }

        return Ok(BaseResponse.Ok("İstifadəçi yeniləndi."));
    }

    [Authorize(Policy = AppPermissions.UserDelete)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete([FromRoute] int id, CancellationToken cancellationToken)
    {
        var result = await _identityAdminService.DeleteUserAsync(id, cancellationToken);
        if (!result.Ok)
            return BadRequest(BaseResponse.Fail(result.Error ?? "İstifadəçi silinmədi."));
        return Ok(BaseResponse.Ok("İstifadəçi silindi."));
    }
}
