namespace Horus.BackendApi.Features.Investigations.CreateInvestigation;

public sealed record Response(Guid Id, InvestigationStatus Status, RiskLevel? RiskLevel);
