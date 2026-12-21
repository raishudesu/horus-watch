using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.ProcessApi.Features.Investigations.GetInvestigation;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Get;
    protected override string Route => "/investigations/{id:guid}";
    protected override string Tag => "Investigations";
    protected override string Summary => "Get an investigation with its full analysis.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .Produces<Response>()
        .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<IResult> Handle(Guid id, ISender sender, CancellationToken cancellationToken) =>
        await sender.Send(new Query(id), cancellationToken) is { } response
            ? TypedResults.Ok(response)
            : TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "Investigation not found.");
}
