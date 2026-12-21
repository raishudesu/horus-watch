namespace Horus.BackendApi.Features.Investigations.GetInvestigation;

/// <summary>
/// UI view of an investigation. PAPI's nested analysis is flattened, deterministic findings and the
/// AI hypothesis are separate fields, and machine codes become display text.
/// </summary>
public sealed record Response(
    Guid Id,
    InvestigationChannel Channel,
    string Content,
    InvestigationStatus Status,
    RiskLevel? RiskLevel,
    IReadOnlyList<IndicatorView> Indicators,
    IReadOnlyList<RuleFindingView> RuleFindings,
    AiAssessmentView? AiAssessment,
    string? AiUnavailableReason,
    string? FailureReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

public sealed record IndicatorView(string Type, string Value, string Normalized);

/// <param name="Evidence">The exact submitted text that triggered the rule.</param>
public sealed record RuleFindingView(string Code, RiskLevel Severity, string Description, string Evidence);

/// <summary>Unverified model hypothesis.</summary>
/// <param name="Category">Display text, e.g. "Investment fraud".</param>
/// <param name="Tactics">Display text, e.g. "credential request".</param>
/// <param name="ModelName">e.g. "ollama · qwen3:4b".</param>
public sealed record AiAssessmentView(string Category, RiskLevel RiskLevel, IReadOnlyList<string> Tactics, string Summary, string ModelName);
