using Horus.BackendApi.Security;
using Horus.BuildingBlocks.Endpoints;
using Microsoft.Extensions.Options;

namespace Horus.BackendApi.Features.Auth.GetAuthStatus;

public sealed record Response(bool Enabled);

/// <summary>Tells the web app whether to show the login screen. No handler: it only reads configuration.</summary>
public sealed class Endpoint : EndpointBase
{
    protected override string Method => HttpMethods.Get;
    protected override string Route => "/auth/status";
    protected override string Tag => "Auth";
    protected override string Summary => "Whether sign-in is required.";
    protected override Delegate Handler => Handle;

    protected override void Configure(RouteHandlerBuilder builder) => builder.AllowAnonymous().Produces<Response>();

    private static Response Handle(IOptions<AuthOptions> auth) => new(auth.Value.Enabled);
}
