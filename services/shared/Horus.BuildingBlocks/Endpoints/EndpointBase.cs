using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Horus.BuildingBlocks.Endpoints;

/// <summary>
/// Explicit contract for reflection-based discovery. Only types implementing it are mapped.
/// </summary>
public interface IEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder app);
}

/// <summary>
/// Template Method base for feature endpoints. <see cref="MapEndpoint"/> fixes the registration
/// lifecycle (map, name, tag, summary, then feature-specific <see cref="Configure"/>); features only
/// supply the variable parts. Holds no business logic: handlers dispatch to MediatR.
/// Endpoint classes must have a parameterless constructor; handler delegates receive services via DI.
/// </summary>
public abstract class EndpointBase : IEndpoint
{
    protected abstract string Method { get; }
    protected abstract string Route { get; }
    protected abstract string Tag { get; }
    protected abstract string Summary { get; }
    protected abstract Delegate Handler { get; }

    /// <summary>Operation id; defaults to the feature folder name, e.g. "CreateInvestigation".</summary>
    protected virtual string Name => GetType().Namespace!.Split('.')[^1];

    /// <summary>Hook for response metadata, authorization, rate limiting, etc.</summary>
    protected virtual void Configure(RouteHandlerBuilder builder) { }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var builder = app.MapMethods(Route, [Method], Handler)
            .WithName(Name)
            .WithTags(Tag)
            .WithSummary(Summary);
        Configure(builder);
    }
}
