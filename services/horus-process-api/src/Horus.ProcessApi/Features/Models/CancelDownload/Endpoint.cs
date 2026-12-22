using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.ProcessApi.Features.Models.CancelDownload;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Delete;
    // Tags contain ':' and '/', so the tag travels in the query string.
    protected override string Route => "/models/downloads";
    protected override string Tag => "Models";
    protected override string Summary => "Cancel a running model download. Downloading the tag again resumes it.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .Produces(StatusCodes.Status202Accepted)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<IResult> Handle(string tag, ISender sender, CancellationToken cancellationToken) =>
        await sender.Send(new Command(tag), cancellationToken)
            ? TypedResults.Accepted("/api/v1/models")
            : TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "This model is not downloading.");
}
