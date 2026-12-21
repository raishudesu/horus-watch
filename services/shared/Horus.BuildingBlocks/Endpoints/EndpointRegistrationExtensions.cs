using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace Horus.BuildingBlocks.Endpoints;

public static class EndpointRegistrationExtensions
{
    /// <summary>Concrete <see cref="IEndpoint"/> types in the assembly, ordered by full name so mapping is deterministic.</summary>
    public static IReadOnlyList<IEndpoint> DiscoverEndpoints(Assembly assembly) =>
        assembly.DefinedTypes
            .Where(t => t is { IsAbstract: false, IsInterface: false } && t.IsAssignableTo(typeof(IEndpoint)))
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .Select(t => (IEndpoint)Activator.CreateInstance(t)!)
            .ToList();

    public static RouteGroupBuilder MapDiscoveredEndpoints(this IEndpointRouteBuilder app, Assembly assembly, string prefix = "/api/v1")
    {
        var group = app.MapGroup(prefix);
        foreach (var endpoint in DiscoverEndpoints(assembly))
            endpoint.MapEndpoint(group);
        return group;
    }
}
