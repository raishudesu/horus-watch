using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Horus.BuildingBlocks.Messaging;

/// <summary>Fire-and-forget events between services: an event published while no one listens is gone.</summary>
public interface IEventPublisher
{
    Task PublishAsync<T>(string channel, T payload);
}

/// <summary>Events from a channel until cancelled or the connection drops; subscribe again then and re-read what was missed.</summary>
public interface IEventStream
{
    /// <returns>One null as soon as the subscription is active (events from then on are not missed), then the events.</returns>
    IAsyncEnumerable<T?> SubscribeAsync<T>(string channel, CancellationToken cancellationToken) where T : class;
}

public sealed class RedisEvents(IConnectionMultiplexer redis, ILogger<RedisEvents> logger) : IEventPublisher, IEventStream
{
    // Enums travel as strings, like every other HORUS contract.
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public Task PublishAsync<T>(string channel, T payload) =>
        redis.GetSubscriber().PublishAsync(RedisChannel.Literal(channel), JsonSerializer.Serialize(payload, Json));

    /// <summary>One Redis subscription per call, all multiplexed over the shared connection.</summary>
    public async IAsyncEnumerable<T?> SubscribeAsync<T>(string channel, [EnumeratorCancellation] CancellationToken cancellationToken) where T : class
    {
        // The client library resubscribes silently after a drop, hiding that events were lost: end the stream instead.
        // Not disposed: the library may still raise the event on another thread after we detach.
        var dropped = new CancellationTokenSource();
        void OnDropped(object? sender, ConnectionFailedEventArgs e) => dropped.Cancel();
        redis.ConnectionFailed += OnDropped;
        ChannelMessageQueue? queue = null;
        try
        {
            queue = await redis.GetSubscriber().SubscribeAsync(RedisChannel.Literal(channel));
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, dropped.Token);
            yield return null;
            while (await NextAsync(queue, stop.Token, cancellationToken) is { } message)
                if (Parse<T>(channel, message) is { } payload) yield return payload;
        }
        finally
        {
            redis.ConnectionFailed -= OnDropped;
            // Fire and forget: waiting for a reply would stall for seconds while Redis is down.
            if (queue is not null) await queue.UnsubscribeAsync(CommandFlags.FireAndForget);
        }
    }

    /// <returns>Null when the connection dropped.</returns>
    private static async Task<string?> NextAsync(ChannelMessageQueue queue, CancellationToken stop, CancellationToken caller)
    {
        try
        {
            return (await queue.ReadAsync(stop)).Message.ToString();
        }
        catch (OperationCanceledException) when (!caller.IsCancellationRequested)
        {
            return null;
        }
    }

    private T? Parse<T>(string channel, string message) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(message, Json);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Ignoring malformed event on {Channel}", channel);
            return null;
        }
    }
}
