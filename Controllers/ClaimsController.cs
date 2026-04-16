using InsuranceClaimsClassifier.Models;
using InsuranceClaimsClassifier.Services;
using Microsoft.AspNetCore.Mvc;

namespace InsuranceClaimsClassifier.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class ClaimsController : ControllerBase
{
    private readonly IClassificationService _classificationService;
    private readonly ILogger<ClaimsController> _logger;

    public ClaimsController(IClassificationService classificationService, ILogger<ClaimsController> logger)
    {
        _classificationService = classificationService;
        _logger = logger;
    }

    /// <summary>
    /// Classify an insurance claim using AI.
    /// Returns claim type, complexity, fraud assessment and AI reasoning.
    /// </summary>
    /// <param name="request">The claim description and optional metadata.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Structured classification result.</returns>
    [HttpPost("classify")]
    [ProducesResponseType(typeof(ClaimClassificationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ClaimClassificationResult>> Classify(
        [FromBody] ClaimRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Description))
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid request",
                Detail = "Claim description cannot be empty.",
                Status = StatusCodes.Status400BadRequest
            });

        if (request.Description.Length < 10)
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid request",
                Detail = "Claim description is too short to classify meaningfully.",
                Status = StatusCodes.Status400BadRequest
            });

        try
        {
            var result = await _classificationService.ClassifyAsync(request, ct);
            return Ok(result);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Anthropic API call failed.");
            return StatusCode(StatusCodes.Status502BadGateway, new ProblemDetails
            {
                Title = "AI service unavailable",
                Detail = "Could not reach the classification service. Please try again shortly.",
                Status = StatusCodes.Status502BadGateway
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception during classification.");
            return StatusCode(StatusCodes.Status500InternalServerError, new ProblemDetails
            {
                Title = "Internal error",
                Detail = "An unexpected error occurred during classification.",
                Status = StatusCodes.Status500InternalServerError
            });
        }
    }

    /// <summary>
    /// Health check endpoint.
    /// </summary>
    [HttpGet("health")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult Health() => Ok(new { status = "healthy", timestamp = DateTime.UtcNow });
}
