using System.Text.Json;
using InsuranceClaimsClassifier.Infrastructure;
using InsuranceClaimsClassifier.Models;

namespace InsuranceClaimsClassifier.Services;

public interface IClassificationService
{
    Task<ClaimClassificationResult> ClassifyAsync(ClaimRequest request, CancellationToken ct = default);
}

/// <summary>
/// Orchestrates AI classification of insurance claims using the Anthropic API.
/// Builds structured prompts, parses JSON responses and combines results
/// with fraud detection before publishing the event.
/// </summary>
public class ClassificationService : IClassificationService
{
    private readonly IAnthropicClient _anthropic;
    private readonly IFraudDetectionService _fraudDetection;
    private readonly IEventLogService _eventLog;
    private readonly ILogger<ClassificationService> _logger;

    // ── System prompt ──────────────────────────────────────────────────────────
    // Instructs Claude to act as a specialist and return strict JSON only.
    // Prompt engineering principles applied:
    //   1. Clear role definition
    //   2. Explicit JSON schema with field types and allowed enum values
    //   3. Negative instruction: no prose outside the JSON block
    //   4. Chain-of-thought for reasoning field to improve accuracy

    private const string SystemPrompt = """
        You are an experienced insurance claims specialist with deep knowledge of Danish and European 
        insurance products including car, home, travel, accident, and liability coverage.

        Your task is to analyze a free-text insurance claim description and return a structured JSON 
        classification. You must respond with ONLY valid JSON — no preamble, no explanation outside the JSON.

        Return this exact structure:
        {
          "claimType": "<one of: Unknown, CarAccident, HomeAndContents, PersonalAccident, Travel, Liability, WorkRelatedInjury, NaturalDisaster, Theft>",
          "complexity": "<one of: Simple, Medium, Complex>",
          "summary": "<one sentence summary of the claim in the same language as the input>",
          "reasoning": "<2-3 sentences explaining your classification decision, considering claim type and complexity>",
          "confidenceScore": <float between 0.0 and 1.0>
        }

        Complexity guidelines:
        - Simple: Clear circumstances, low value, standard coverage (e.g. minor car scratch, stolen bicycle)
        - Medium: Multiple parties or unclear liability, moderate value, requires caseworker review
        - Complex: High value, disputed liability, potential fraud indicators, legal implications, or permanent injury

        Confidence score guidelines:
        - 0.9–1.0: Unambiguous claim with clear type and circumstances
        - 0.7–0.89: Likely classification but some ambiguity
        - Below 0.7: Insufficient information or multiple possible claim types
        """;

    public ClassificationService(
        IAnthropicClient anthropic,
        IFraudDetectionService fraudDetection,
        IEventLogService eventLog,
        ILogger<ClassificationService> logger)
    {
        _anthropic = anthropic;
        _fraudDetection = fraudDetection;
        _eventLog = eventLog;
        _logger = logger;
    }

    public async Task<ClaimClassificationResult> ClassifyAsync(ClaimRequest request, CancellationToken ct = default)
    {
        _logger.LogInformation("Starting classification. CustomerId: {CustomerId}", request.CustomerId ?? "anonymous");

        // Step 1: Call AI for classification
        var userMessage = BuildUserMessage(request);
        var rawResponse = await _anthropic.CompleteAsync(SystemPrompt, userMessage, ct);

        // Step 2: Parse AI response
        var aiResult = ParseAiResponse(rawResponse);

        // Step 3: Run fraud detection in parallel logic (already fast — rule-based)
        var fraudAssessment = _fraudDetection.Assess(request, aiResult.ClaimType, aiResult.Complexity);

        if (fraudAssessment.IsFlagged)
        {
            _logger.LogWarning(
                "Fraud flagged for claim. RiskLevel: {RiskLevel}, Reasons: {Reasons}",
                fraudAssessment.RiskLevel,
                string.Join(" | ", fraudAssessment.FlaggedReasons));
        }

        // Step 4: Assemble final result
        var result = new ClaimClassificationResult
        {
            OriginalDescription = request.Description,
            ClaimType = aiResult.ClaimType,
            Complexity = aiResult.Complexity,
            Summary = aiResult.Summary,
            Reasoning = aiResult.Reasoning,
            ConfidenceScore = aiResult.ConfidenceScore,
            FraudAssessment = fraudAssessment
        };

        // Step 5: Publish business event to RabbitMQ
        await _eventLog.PublishClassificationEventAsync(result, ct);

        return result;
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    private static string BuildUserMessage(ClaimRequest request)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Please classify the following insurance claim:");
        sb.AppendLine();
        sb.AppendLine($"Claim description: {request.Description}");

        if (!string.IsNullOrWhiteSpace(request.PolicyNumber))
            sb.AppendLine($"Policy number: {request.PolicyNumber}");

        return sb.ToString();
    }

    private AiClassificationResponse ParseAiResponse(string raw)
    {
        try
        {
            // Strip potential markdown code fences Claude may add
            var json = raw.Trim();
            if (json.StartsWith("```"))
            {
                var start = json.IndexOf('{');
                var end = json.LastIndexOf('}');
                if (start >= 0 && end > start)
                    json = json[start..(end + 1)];
            }

            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
            };

            return JsonSerializer.Deserialize<AiClassificationResponse>(json, options)
                   ?? throw new JsonException("Deserialization returned null");
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Failed to parse AI response: {Raw}", raw);
            throw new InvalidOperationException("AI returned an unexpected response format.", ex);
        }
    }

    // Internal DTO matching the AI JSON schema
    private record AiClassificationResponse
    {
        public ClaimType ClaimType { get; init; }
        public ComplexityLevel Complexity { get; init; }
        public string Summary { get; init; } = string.Empty;
        public string Reasoning { get; init; } = string.Empty;
        public double ConfidenceScore { get; init; }
    }
}
