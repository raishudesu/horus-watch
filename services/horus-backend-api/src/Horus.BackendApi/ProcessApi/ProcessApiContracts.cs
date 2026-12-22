using Horus.BackendApi.Features.Investigations;
using Horus.BackendApi.Features.Models;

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

public sealed record PapiModels(
    string ActiveModel,
    string SuggestedModel,
    PapiSystemSpecs Specs,
    bool RuntimeAvailable,
    IReadOnlyList<PapiModelItem> Models);

public sealed record PapiSystemSpecs(long MemoryBytes, int CpuCores);

public sealed record PapiModelItem(
    string Tag,
    string? Description,
    long? DownloadBytes,
    long? MinMemoryBytes,
    bool? FitsThisMachine,
    bool Installed,
    long? SizeBytes,
    bool Active,
    bool Suggested,
    PapiModelDownload? Download);

public sealed record PapiModelDownload(string Tag, ModelDownloadState State, string Status, long CompletedBytes, long TotalBytes, string? Error);

/// <summary>Result of a model command: success, or a 404/409 whose problem title is meant for the operator.</summary>
public sealed record PapiOutcome(int StatusCode, string? Title)
{
    public bool Succeeded => StatusCode is >= 200 and < 300;
}
