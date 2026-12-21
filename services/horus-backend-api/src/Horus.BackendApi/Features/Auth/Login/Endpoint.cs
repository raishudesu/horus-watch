using Horus.BackendApi.Security;
using Horus.BuildingBlocks.Endpoints;
using MediatR;
using Microsoft.Extensions.Options;

namespace Horus.BackendApi.Features.Auth.Login;

public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Post;
    protected override string Route => "/auth/token";
    protected override string Tag => "Auth";
    protected override string Summary => "Exchange the operator's username and password for an access token.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder
        .AllowAnonymous()
        .RequireRateLimiting(SecurityRegistration.LoginPolicy)
        .Produces<Response>()
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

    private static async Task<IResult> Handle(Command command, ISender sender, IOptions<AuthOptions> auth, CancellationToken cancellationToken) =>
        !auth.Value.Enabled
            ? TypedResults.Problem(title: "Sign-in is disabled (Auth:Enabled=false).", statusCode: StatusCodes.Status404NotFound)
            : await sender.Send(command, cancellationToken) is { } response
            ? TypedResults.Ok(response)
            : TypedResults.Problem(title: "Wrong username or password.", statusCode: StatusCodes.Status401Unauthorized);
}
