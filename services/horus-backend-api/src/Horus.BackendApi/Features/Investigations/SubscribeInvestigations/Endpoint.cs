using Horus.BuildingBlocks.Endpoints;
using Horus.BuildingBlocks.Messaging;
using MediatR;

namespace Horus.BackendApi.Features.Investigations.SubscribeInvestigations;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Get;
    protected override string Route => "/investigations/events";
    protected override string Tag => "Investigations";
    protected override string Summary => "Server-sent events: 'ready' on connect, then one 'settled' event each time an investigation leaves Pending.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder.Produces<Response>(contentType: "text/event-stream");

    private static IResult Handle(ISender sender, CancellationToken cancellationToken) =>
        ServerSentEvents.Stream(sender.CreateStream(new Query(), cancellationToken), "settled");
}
