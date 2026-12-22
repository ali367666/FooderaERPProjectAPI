using API.Extensions;
using Application.Common.Responce;
using Application.MyProfile.Commands.ChangeMyPassword;
using Application.MyProfile.Commands.UpdateMyProfile;
using Application.MyProfile.Dtos.Request;
using Application.MyProfile.Commands.RemoveMyAvatar;
using Application.MyProfile.Commands.UploadMyAvatar;
using Application.MyProfile.Dtos.Response;
using Application.MyProfile.Queries.GetMyProfile;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>The signed-in user's own profile. No permission is needed: the user id always comes from the token.</summary>
[Route("api/profile")]
[ApiController]
[Authorize]
public class ProfileController : ControllerBase
{
    private static readonly Dictionary<string, string> PhotoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp"
    };

    private const long MaxPhotoSizeBytes = 5 * 1024 * 1024;

    private readonly IMediator _mediator;

    public ProfileController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var profile = await _mediator.Send(new GetMyProfileQuery(), cancellationToken);
        if (profile is null)
            return NotFound(BaseResponse<ProfileDto>.Fail("İstifadəçi tapılmadı."));
        return Ok(BaseResponse<ProfileDto>.Ok(profile));
    }

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] UpdateMyProfileRequest request, CancellationToken cancellationToken)
    {
        await _mediator.Send(new UpdateMyProfileCommand(request), cancellationToken);
        return Ok(BaseResponse.Ok("Məlumatlar yadda saxlanıldı."));
    }

    [EnableRateLimiting(RateLimitingExtensions.Secret)]
    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangeMyPasswordRequest request, CancellationToken cancellationToken)
    {
        await _mediator.Send(new ChangeMyPasswordCommand(request), cancellationToken);
        return Ok(BaseResponse.Ok("Parol dəyişdirildi."));
    }

    [HttpPost("avatar")]
    public async Task<IActionResult> UploadAvatar(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(BaseResponse.Fail("Fayl seçilməyib."));

        if (file.Length > MaxPhotoSizeBytes)
            return BadRequest(BaseResponse.Fail("Şəkil 5MB-dan böyük ola bilməz."));

        if (!PhotoExtensions.TryGetValue(file.ContentType, out var extension))
            return BadRequest(BaseResponse.Fail("Yalnız JPG, PNG və ya WEBP şəkil qəbul olunur."));

        await using var stream = file.OpenReadStream();
        var url = await _mediator.Send(new UploadMyAvatarCommand(stream, extension, file.ContentType), cancellationToken);
        if (url is null)
            return NotFound(BaseResponse.Fail("İstifadəçi tapılmadı."));

        return Ok(BaseResponse<string>.Ok(url, "Şəkil yükləndi."));
    }

    [HttpDelete("avatar")]
    public async Task<IActionResult> RemoveAvatar(CancellationToken cancellationToken)
    {
        if (!await _mediator.Send(new RemoveMyAvatarCommand(), cancellationToken))
            return NotFound(BaseResponse.Fail("İstifadəçi tapılmadı."));
        return Ok(BaseResponse.Ok("Şəkil silindi."));
    }
}
