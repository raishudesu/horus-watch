namespace Horus.BackendApi.Features.Investigations.SearchInvestigations;

public sealed record Response(IReadOnlyList<Item> Items);

public sealed record Item(
    Guid Id,
    InvestigationChannel Channel,
    InvestigationStatus Status,
    RiskLevel? RiskLevel,
    string Preview,
    DateTimeOffset CreatedAt);
