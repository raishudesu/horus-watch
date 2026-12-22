using Horus.BuildingBlocks.Messaging;
using MediatR;

namespace Horus.BackendApi.Features.Investigations.SubscribeInvestigations;

public sealed class Handler(IEventStream events) : IStreamRequestHandler<Query, Response?>
{
    public IAsyncEnumerable<Response?> Handle(Query query, CancellationToken cancellationToken) =>
        events.SubscribeAsync<Response>(RedisRegistration.InvestigationSettledChannel, cancellationToken);
}
