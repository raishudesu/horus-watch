using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.ProcessApi.Features.Models.GetModels;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Get;
    protected override string Route => "/models";
    protected override string Tag => "Models";
    protected override string Summary => "List catalog and installed models, the active one, running downloads and a suggestion for this machine.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder.Produces<Response>();

    private static async Task<IResult> Handle(ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new Query(), cancellationToken));
}
