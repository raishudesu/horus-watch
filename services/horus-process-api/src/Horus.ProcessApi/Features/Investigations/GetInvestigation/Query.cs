using MediatR;

namespace Horus.ProcessApi.Features.Investigations.GetInvestigation;

/// <returns>Null when not found.</returns>
public sealed record Query(Guid Id) : IRequest<Response?>;
