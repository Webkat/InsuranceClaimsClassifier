using InsuranceClaimsClassifier.Models;

namespace InsuranceClaimsClassifier.Services;

public interface IFraudDetectionService
{
    FraudAssessment Assess(ClaimRequest request, ClaimType claimType, ComplexityLevel complexity);
}

/// <summary>
/// Rule-based fraud detection running in parallel with AI classification.
/// Flags suspicious patterns based on domain knowledge from the insurance industry.
/// Inspired by the fraud investigation request/response logging built at Alka.
/// </summary>
public class FraudDetectionService : IFraudDetectionService
{
    // High-risk keywords often associated with exaggerated or staged claims
    private static readonly string[] HighRiskKeywords =
    [
        "lawyer", "advokat", "solicitor", "sue", "sagsøge",
        "witness", "vidne", "cash only", "kontant", "no receipt",
        "ingen kvittering", "tidligere", "previous claim", "samme skade"
    ];

    // Phrases suggesting vague or unverifiable circumstances
    private static readonly string[] VagueCircumstancePatterns =
    [
        "i don't remember", "husker ikke", "not sure when",
        "ved ikke hvornår", "somewhere", "et sted", "somehow", "på en eller anden måde"
    ];

    public FraudAssessment Assess(ClaimRequest request, ClaimType claimType, ComplexityLevel complexity)
    {
        var reasons = new List<string>();
        var description = request.Description.ToLowerInvariant();

        // Rule 1: High-risk legal / cash keywords
        var matchedKeywords = HighRiskKeywords
            .Where(kw => description.Contains(kw))
            .ToList();

        if (matchedKeywords.Count > 0)
            reasons.Add($"Description contains high-risk terms: {string.Join(", ", matchedKeywords)}");

        // Rule 2: Vague circumstances
        var vagueMatches = VagueCircumstancePatterns
            .Where(p => description.Contains(p))
            .ToList();

        if (vagueMatches.Count > 0)
            reasons.Add("Claim contains vague or unverifiable circumstances");

        // Rule 3: Very short description for a complex claim — insufficient detail
        if (complexity == ComplexityLevel.Complex && request.Description.Length < 80)
            reasons.Add("Complex claim submitted with unusually brief description");

        // Rule 4: Theft claim with no location or time reference
        if (claimType == ClaimType.Theft &&
            !description.Contains("address") && !description.Contains("adresse") &&
            !description.Contains("at ") && !description.Contains("klokken") &&
            !description.Contains("time") && !description.Contains("dato"))
        {
            reasons.Add("Theft claim lacks location or time details");
        }

        // Rule 5: Personal accident with mention of legal action
        if (claimType == ClaimType.PersonalAccident &&
            (description.Contains("lawyer") || description.Contains("advokat") || description.Contains("sue")))
        {
            reasons.Add("Personal accident claim with pre-emptive legal language");
        }

        var riskLevel = reasons.Count switch
        {
            0 => FraudRiskLevel.Low,
            1 => FraudRiskLevel.Medium,
            _ => FraudRiskLevel.High
        };

        return new FraudAssessment
        {
            IsFlagged = reasons.Count > 0,
            RiskLevel = riskLevel,
            FlaggedReasons = reasons
        };
    }
}
