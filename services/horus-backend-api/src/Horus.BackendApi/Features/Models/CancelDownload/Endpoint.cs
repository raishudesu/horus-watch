using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.BackendApi.Features.Models.CancelDownload;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Delete;
    // Tags contain ':' and '/', so the tag travels in the query string.
    protected override string Route => "/models/downloads";
    protected override string Tag => "Models";
    protected override string Summary => "Cancel a running model download. A 'Cancelled' event follows on the download stream.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .Produces(StatusCodes.Status202Accepted)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static async Task<IResult> Handle(string tag, ISender sender, CancellationToken cancellationToken) =>
        (await sender.Send(new Command(tag), cancellationToken)).ToResult(TypedResults.Accepted("/api/v1/models"));
}
