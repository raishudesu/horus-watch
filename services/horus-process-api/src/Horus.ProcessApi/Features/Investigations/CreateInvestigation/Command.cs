using MediatR;

namespace Horus.ProcessApi.Features.Investigations.CreateInvestigation;

public sealed record Command(Channel Channel, string Content) : IRequest<Response>;
