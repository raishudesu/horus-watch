namespace Horus.BackendApi.Features.Investigations.SubscribeInvestigations;

/// <summary>An investigation left Pending. The client re-reads it with GET /investigations/{id}.</summary>
public sealed record Response(Guid Id, InvestigationStatus Status);
