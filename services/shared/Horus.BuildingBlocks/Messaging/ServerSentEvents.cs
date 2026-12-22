using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http;

namespace Horus.BuildingBlocks.Messaging;

public static class ServerSentEvents
{
    /// <summary>Sent once the subscription is active, so a client that re-reads its data on it misses nothing.</summary>
    public const string ReadyEvent = "ready";

    /// <summary>SSE response for an <see cref="IEventStream"/>: its null marker as <see cref="ReadyEvent"/>, every event as <paramref name="eventType"/>.</summary>
    public static IResult Stream<T>(IAsyncEnumerable<T?> items, string eventType) where T : class =>
        TypedResults.ServerSentEvents(Named(items, eventType));

    private static async IAsyncEnumerable<SseItem<T?>> Named<T>(IAsyncEnumerable<T?> items, string eventType, [EnumeratorCancellation] CancellationToken cancellationToken = default) where T : class
    {
        await foreach (var item in items.WithCancellation(cancellationToken))
            yield return new SseItem<T?>(item, item is null ? ReadyEvent : eventType);
    }
}
