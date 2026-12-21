using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.ProcessApi.Features.Investigations.CreateInvestigation;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Post;
    protected override string Route => "/investigations";
    protected override string Tag => "Investigations";
    protected override string Summary => "Submit suspicious content for investigation.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .WithDescription("Saves the submission as Pending and returns 202 at once. A background worker runs rules and the model; poll the Location until the status is Completed or Failed.")
        .Produces<Response>(StatusCodes.Status202Accepted)
        .ProducesValidationProblem();

    private static async Task<IResult> Handle(Command command, ISender sender, CancellationToken cancellationToken)
    {
        var response = await sender.Send(command, cancellationToken);
        return TypedResults.Accepted($"/api/v1/investigations/{response.Id}", response);
    }
}
