using Horus.BuildingBlocks.Endpoints;
using MediatR;

namespace Horus.ProcessApi.Features.Investigations.SearchInvestigations;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Get;
    protected override string Route => "/investigations";
    protected override string Tag => "Investigations";
    protected override string Summary => "Search previous investigations, newest first.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .Produces<Response>()
        .ProducesValidationProblem();

    private static async Task<IResult> Handle(
        string? term, Channel? channel, int? limit, ISender sender, CancellationToken cancellationToken) =>
        TypedResults.Ok(await sender.Send(new Query(term, channel, limit ?? Query.DefaultLimit), cancellationToken));
}
