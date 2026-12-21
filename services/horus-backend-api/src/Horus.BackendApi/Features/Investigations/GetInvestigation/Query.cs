using MediatR;

namespace Horus.BackendApi.Features.Investigations.GetInvestigation;

/// <returns>Null when not found.</returns>
public sealed record Query(Guid Id) : IRequest<Response?>;
