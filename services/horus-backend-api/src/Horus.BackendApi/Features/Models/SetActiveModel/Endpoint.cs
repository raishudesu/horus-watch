using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.BackendApi.Features.Models.SetActiveModel;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Put;
    protected override string Route => "/models/active";
    protected override string Tag => "Models";
    protected override string Summary => "Choose the model new analyses run on. It must be downloaded.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .Produces(StatusCodes.Status204NoContent)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static async Task<IResult> Handle(Command command, ISender sender, CancellationToken cancellationToken) =>
        (await sender.Send(command, cancellationToken)).ToResult(TypedResults.NoContent());
}
