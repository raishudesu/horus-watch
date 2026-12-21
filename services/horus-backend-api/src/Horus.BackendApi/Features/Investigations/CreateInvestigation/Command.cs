using MediatR;

namespace Horus.BackendApi.Features.Investigations.CreateInvestigation;

public sealed record Command(InvestigationChannel Channel, string Content) : IRequest<Response>;
