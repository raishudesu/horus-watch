using Horus.BackendApi.Security;
using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.BackendApi.Features.Investigations.CreateInvestigation;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Post;
    protected override string Route => "/investigations";
    protected override string Tag => "Investigations";
    protected override string Summary => "Submit suspicious content for investigation.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .WithDescription("Forwards to PAPI, which saves the submission as Pending and analyses it in the background. Poll the Location until Completed or Failed. Never retried: the call persists data. Rate limited per user.")
        .RequireRateLimiting(SecurityRegistration.SubmitPolicy)
        .Produces<Response>(StatusCodes.Status202Accepted)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status429TooManyRequests)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static async Task<IResult> Handle(Command command, ISender sender, CancellationToken cancellationToken)
    {
        var response = await sender.Send(command, cancellationToken);
        return TypedResults.Accepted($"/api/v1/investigations/{response.Id}", response);
    }
}
