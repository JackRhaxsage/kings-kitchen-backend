using KingsKitchen.Api.Middleware;
using KingsKitchen.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KingsKitchen.Api.Controllers;

[ApiController]
[Route("api/uploads")]
[Authorize(Roles = Roles.Admin)]
public class UploadsController(IWebHostEnvironment env) : ControllerBase
{
    private const long MaxFileBytes = 5 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".gif"
    };

    [HttpPost("images")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> UploadImage(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new AppException("VALIDATION_ERROR", "Please choose an image file.");

        if (file.Length > MaxFileBytes)
            throw new AppException("FILE_TOO_LARGE", "Image must be smaller than 5MB.");

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext) ||
            !file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".svg", StringComparison.OrdinalIgnoreCase))
        {
            throw new AppException("INVALID_FILE_TYPE", "Only JPG, PNG, WebP, or GIF images are allowed.");
        }

        var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        var uploadsDir = Path.Combine(webRoot, "uploads");
        Directory.CreateDirectory(uploadsDir);

        var fileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(uploadsDir, fileName);

        await using (var stream = new FileStream(fullPath, FileMode.CreateNew))
        {
            await file.CopyToAsync(stream, ct);
        }

        var url = $"{Request.Scheme}://{Request.Host}{Request.PathBase}/uploads/{fileName}";
        return StatusCode(StatusCodes.Status201Created, new { url });
    }
}
