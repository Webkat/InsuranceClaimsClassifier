namespace InsuranceClaimsClassifier.Models;

/// <summary>
/// Incoming claim description from client (e.g. web form or internal system).
/// </summary>
public record ClaimRequest
{
    /// <summary>
    /// Free-text description of the insurance claim as submitted by the claimant.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// Optional: customer ID for cross-referencing with core system (e.g. TIA7).
    /// </summary>
    public string? CustomerId { get; init; }

    /// <summary>
    /// Optional: policy number to enrich fraud analysis.
    /// </summary>
    public string? PolicyNumber { get; init; }
}

/// <summary>
/// Structured classification result returned to the caller.
/// </summary>
public record ClaimClassificationResult
{
    /// <summary>Unique ID for this classification event (used in event log).</summary>
    public Guid ClassificationId { get; init; } = Guid.NewGuid();

    /// <summary>Timestamp of classification (UTC).</summary>
    public DateTime ClassifiedAt { get; init; } = DateTime.UtcNow;

    /// <summary>The original claim description.</summary>
    public required string OriginalDescription { get; init; }

    /// <summary>Detected claim category.</summary>
    public required ClaimType ClaimType { get; init; }

    /// <summary>Estimated handling complexity.</summary>
    public required ComplexityLevel Complexity { get; init; }

    /// <summary>Short human-readable summary of the claim (AI generated).</summary>
    public required string Summary { get; init; }

    /// <summary>AI reasoning for the classification.</summary>
    public required string Reasoning { get; init; }

    /// <summary>Fraud risk assessment result.</summary>
    public required FraudAssessment FraudAssessment { get; init; }

    /// <summary>Confidence score 0.0 - 1.0 returned by the AI model.</summary>
    public double ConfidenceScore { get; init; }
}

/// <summary>
/// Result from the fraud detection service.
/// </summary>
public record FraudAssessment
{
    public bool IsFlagged { get; init; }
    public FraudRiskLevel RiskLevel { get; init; }
    public List<string> FlaggedReasons { get; init; } = [];
}

// ── Enums ────────────────────────────────────────────────────────────────────

public enum ClaimType
{
    Unknown,
    CarAccident,
    HomeAndContents,
    PersonalAccident,
    Travel,
    Liability,
    WorkRelatedInjury,
    NaturalDisaster,
    Theft
}

public enum ComplexityLevel
{
    Simple,     // Straightforward, likely automated handling
    Medium,     // Needs caseworker review
    Complex     // Requires specialist or legal involvement
}

public enum FraudRiskLevel
{
    Low,
    Medium,
    High
}
