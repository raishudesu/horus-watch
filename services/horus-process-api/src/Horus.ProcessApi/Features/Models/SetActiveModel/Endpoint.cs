using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.ProcessApi.Features.Models.SetActiveModel;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Put;
    protected override string Route => "/models/active";
    protected override string Tag => "Models";
    protected override string Summary => "Choose the model new analyses run on. It must be installed.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .Produces<Response>()
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status409Conflict);

    private static async Task<IResult> Handle(Command command, ISender sender, CancellationToken cancellationToken) =>
        await sender.Send(command, cancellationToken) is { } response
            ? TypedResults.Ok(response)
            : TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "Download the model before using it.");
}
