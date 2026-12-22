using MediatR;

namespace Horus.BackendApi.Features.Models.SubscribeModelDownloads;

/// <summary>Endless stream of download progress until the client disconnects. Starts with a null once subscribed.</summary>
public sealed record Query : IStreamRequest<Response?>;
