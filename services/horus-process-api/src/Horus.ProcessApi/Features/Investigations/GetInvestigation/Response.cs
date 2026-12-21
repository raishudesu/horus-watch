
namespace Horus.ProcessApi.Features.Investigations.GetInvestigation;

public sealed record Response(
    Guid Id,
    Channel Channel,
    string Content,
    InvestigationStatus Status,
    RiskLevel? RiskLevel,
    Analysis? Analysis,
    string? FailureReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);
