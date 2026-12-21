using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.ProcessApi.Features.Investigations.CreateInvestigation;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Post;
    protected override string Route => "/investigations";
    protected override string Tag => "Investigations";
    protected override string Summary => "Submit suspicious content and run an investigation.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .WithDescription("Persists the submission, then runs rules and the model. If the model is down the analysis is rule-only; Failed only on unexpected errors.")
        .Produces<Response>(StatusCodes.Status201Created)
        .ProducesValidationProblem();

    private static async Task<IResult> Handle(Command command, ISender sender, CancellationToken cancellationToken)
    {
        var response = await sender.Send(command, cancellationToken);
        return TypedResults.Created($"/api/v1/investigations/{response.Id}", response);
    }
}
