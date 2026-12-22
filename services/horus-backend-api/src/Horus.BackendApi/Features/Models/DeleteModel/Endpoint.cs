using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.BackendApi.Features.Models.DeleteModel;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Delete;
    // Tags contain ':' and '/', so the tag travels in the query string.
    protected override string Route => "/models";
    protected override string Tag => "Models";
    protected override string Summary => "Remove a downloaded model to free disk. The active model cannot be removed.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .Produces(StatusCodes.Status204NoContent)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static async Task<IResult> Handle(string tag, ISender sender, CancellationToken cancellationToken) =>
        (await sender.Send(new Command(tag), cancellationToken)).ToResult(TypedResults.NoContent());
}
