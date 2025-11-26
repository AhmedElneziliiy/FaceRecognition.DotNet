using FaceRecognition.Core.Services;
using Microsoft.AspNetCore.Mvc;

namespace FaceRecognition.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class FaceVerificationController : ControllerBase
{
    private readonly IFaceVerificationService _faceService;
    private readonly ILogger<FaceVerificationController> _logger;

    public FaceVerificationController(
        IFaceVerificationService faceService,
        ILogger<FaceVerificationController> logger)
    {
        _faceService = faceService;
        _logger = logger;
    }

    /// <summary>
    /// Health check endpoint
    /// </summary>
    [HttpGet("health")]
    public IActionResult Health()
    {
        return Ok(new { status = "healthy", timestamp = DateTime.UtcNow });
    }

    /// <summary>
    /// Verify if two faces belong to the same person
    /// </summary>
    [HttpPost("verify")]
    public async Task<IActionResult> Verify(IFormFile file1, IFormFile file2, CancellationToken cancellationToken)
    {
        if (file1 == null || file1.Length == 0 || file2 == null || file2.Length == 0)
            return BadRequest(new { success = false, error = "Two files are required" });

        try
        {
            using var ms1 = new MemoryStream();
            using var ms2 = new MemoryStream();

            await file1.CopyToAsync(ms1, cancellationToken);
            await file2.CopyToAsync(ms2, cancellationToken);

            var result = await _faceService.VerifyAsync(ms1.ToArray(), ms2.ToArray(), cancellationToken);

            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in Verify endpoint");
            return StatusCode(500, new { success = false, error = "Internal server error" });
        }
    }
}
