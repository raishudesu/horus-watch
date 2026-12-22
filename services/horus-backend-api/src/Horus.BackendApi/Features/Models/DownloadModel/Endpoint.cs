using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.BackendApi.Features.Models.DownloadModel;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Post;
    protected override string Route => "/models/downloads";
    protected override string Tag => "Models";
    protected override string Summary => "Start downloading a model. Follow it on GET /models/downloads/events.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .Produces(StatusCodes.Status202Accepted)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static async Task<IResult> Handle(Command command, ISender sender, CancellationToken cancellationToken) =>
        (await sender.Send(command, cancellationToken)).ToResult(TypedResults.Accepted("/api/v1/models"));
}
