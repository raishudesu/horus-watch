using MediatR;

namespace Horus.BackendApi.Features.Investigations.SearchInvestigations;

/// <param name="Term">Case-insensitive substring of the submitted content.</param>
public sealed record Query(string? Term, InvestigationChannel? Channel, int Limit) : IRequest<Response>
{
    public const int DefaultLimit = 20;
}
