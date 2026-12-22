using MediatR;

namespace Horus.BackendApi.Features.Investigations.SubscribeInvestigations;

/// <summary>Endless stream of settled events until the client disconnects. Starts with a null once subscribed.</summary>
public sealed record Query : IStreamRequest<Response?>;
