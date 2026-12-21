using Application.Common.Interfaces.Abstracts.İnterfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[Route("api/files")]
[ApiController]
[Authorize]
public class FilesController : ControllerBase
{
    // The ending of the stored file comes from the declared type, never from the sent name:
    // a file called x.html or x.exe must not be kept under that ending.
    private static readonly Dictionary<string, string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["image/svg+xml"] = ".svg",
    };

    private const long MaxFileSizeBytes = 5 * 1024 * 1024;

    private readonly IFileStorageService _fileStorageService;

    public FilesController(IFileStorageService fileStorageService)
    {
        _fileStorageService = fileStorageService;
    }

    [Authorize(Policy = API.Extensions.AuthorizationExtensions.FileUploadPolicy)]
    [HttpPost("upload")]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { success = false, message = "Fayl seçilməyib." });

        if (file.Length > MaxFileSizeBytes)
            return BadRequest(new { success = false, message = "Fayl 5MB-dan böyük ola bilməz." });

        if (!AllowedContentTypes.TryGetValue(file.ContentType, out var extension))
            return BadRequest(new { success = false, message = "Yalnız JPG, PNG, WEBP və ya SVG şəkil qəbul olunur." });

        await using var stream = file.OpenReadStream();
        var url = await _fileStorageService.UploadAsync(stream, "file" + extension, file.ContentType, cancellationToken);

        return Ok(new { success = true, data = new { url } });
    }
}
