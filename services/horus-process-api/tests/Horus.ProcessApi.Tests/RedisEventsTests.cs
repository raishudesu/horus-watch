using DotNet.Testcontainers.Builders;
using Horus.BuildingBlocks.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using StackExchange.Redis;

namespace Horus.ProcessApi.Tests;

/// <summary>The shared pub/sub against a real Redis (Testcontainers; needs Docker).</summary>
public class RedisEventsTests
{
    private sealed record Ping(string Text);

    [Fact]
    public async Task Delivers_events_and_ends_the_stream_when_redis_drops()
    {
        await using var container = new ContainerBuilder("redis:7-alpine")
            .WithPortBinding(6379, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("redis-cli", "ping"))
            .Build();
        await container.StartAsync();
        await using var redis = await ConnectionMultiplexer.ConnectAsync($"{container.Hostname}:{container.GetMappedPublicPort(6379)},abortConnect=false");
        var events = new RedisEvents(redis, NullLogger<RedisEvents>.Instance);
        // The timeout cancels, which throws: only a drop ends the stream normally.
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var stream = events.SubscribeAsync<Ping>("test", timeout.Token).GetAsyncEnumerator(timeout.Token);

        Assert.True(await stream.MoveNextAsync());
        Assert.Null(stream.Current); // subscribed
        await events.PublishAsync("test", new Ping("hi"));
        Assert.True(await stream.MoveNextAsync());
        Assert.Equal("hi", stream.Current!.Text);

        var next = stream.MoveNextAsync().AsTask();
        await container.StopAsync();
        Assert.False(await next);
    }
}
