using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.ProcessApi.Features.Models.DownloadModel;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Post;
    protected override string Route => "/models/downloads";
    protected override string Tag => "Models";
    protected override string Summary => "Download a model to the model host.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .WithDescription("Returns 202 at once. Progress is published on Redis and listed by GET /models while it runs.")
        .Produces<Response>(StatusCodes.Status202Accepted)
        .ProducesValidationProblem();

    private static async Task<IResult> Handle(Command command, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Accepted("/api/v1/models", await sender.Send(command, cancellationToken));
}
