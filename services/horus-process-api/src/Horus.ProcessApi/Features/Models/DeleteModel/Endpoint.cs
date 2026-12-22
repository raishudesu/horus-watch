using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.ProcessApi.Features.Models.DeleteModel;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Delete;
    // Tags contain ':' and '/', so the tag travels in the query string.
    protected override string Route => "/models";
    protected override string Tag => "Models";
    protected override string Summary => "Remove a downloaded model from the model host. Not the active one.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .Produces(StatusCodes.Status204NoContent)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

    private static async Task<IResult> Handle(string tag, ISender sender, CancellationToken cancellationToken) =>
        await sender.Send(new Command(tag), cancellationToken) switch
        {
            Result.Deleted => TypedResults.NoContent(),
            Result.NotFound => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "Model is not installed."),
            Result.Active => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "This model is in use. Switch to another model first."),
            _ => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "This model is still downloading."),
        };
}
