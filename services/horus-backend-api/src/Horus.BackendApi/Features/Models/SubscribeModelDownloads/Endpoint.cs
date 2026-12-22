using Horus.BuildingBlocks.Endpoints;
using Horus.BuildingBlocks.Messaging;
using MediatR;

namespace Horus.BackendApi.Features.Models.SubscribeModelDownloads;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Get;
    protected override string Route => "/models/downloads/events";
    protected override string Tag => "Models";
    protected override string Summary => "Server-sent events: 'ready' on connect, then 'download' progress a few times a second while models download, then Completed or Failed.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder.Produces<Response>(contentType: "text/event-stream");

    private static IResult Handle(ISender sender, CancellationToken cancellationToken) =>
        ServerSentEvents.Stream(sender.CreateStream(new Query(), cancellationToken), "download");
}
