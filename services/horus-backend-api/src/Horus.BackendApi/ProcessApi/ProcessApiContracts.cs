using Horus.BackendApi.Features.Investigations;

namespace Horus.BackendApi.ProcessApi;

// PAPI wire contracts (XAPI's copy; the services share no assemblies).
// Slices reshape these into UI DTOs; they are never returned to the browser as-is.

public sealed record PapiCreateInvestigation(InvestigationChannel Channel, string Content);

public sealed record PapiCreated(Guid Id, InvestigationStatus Status, RiskLevel? RiskLevel);

public sealed record PapiInvestigation(
    Guid Id,
    InvestigationChannel Channel,
    string Content,
    InvestigationStatus Status,
    RiskLevel? RiskLevel,
    PapiAnalysis? Analysis,
    string? FailureReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

/// <summary>Analysis contract v1.</summary>
public sealed record PapiAnalysis(
    string ContractVersion,
    RiskLevel RiskLevel,
    IReadOnlyList<PapiIndicator> Indicators,
    IReadOnlyList<PapiFinding> Findings,
    PapiModelAssessment? Model,
    string? ModelError);

public sealed record PapiIndicator(string Type, string Value, string Normalized);

public sealed record PapiFinding(string Code, RiskLevel Severity, string Description, string Evidence);

public sealed record PapiModelAssessment(string Provider, string Model, string Category, RiskLevel RiskLevel, IReadOnlyList<string> Tactics, string Summary);

public sealed record PapiSearchResult(IReadOnlyList<PapiInvestigationSummary> Items);

public sealed record PapiInvestigationSummary(
    Guid Id, InvestigationChannel Channel, InvestigationStatus Status, RiskLevel? RiskLevel, string Preview, DateTimeOffset CreatedAt);
