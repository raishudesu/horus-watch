namespace Horus.ProcessApi.Features.Investigations.SearchInvestigations;

public sealed record Response(IReadOnlyList<Item> Items);

public sealed record Item(
    Guid Id,
    Channel Channel,
    InvestigationStatus Status,
    RiskLevel? RiskLevel,
    string Preview,
    DateTimeOffset CreatedAt);
