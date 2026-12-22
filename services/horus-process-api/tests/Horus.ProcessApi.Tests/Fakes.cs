using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using Horus.BuildingBlocks.Messaging;

namespace Horus.ProcessApi.Tests;

/// <summary>Records events (as the JSON Redis would carry) instead of publishing them.</summary>
public sealed class FakeEventPublisher : IEventPublisher
{
    private readonly ConcurrentQueue<(string Channel, JsonNode Payload)> _published = new();

    public Task PublishAsync<T>(string channel, T payload)
    {
        _published.Enqueue((channel, JsonNode.Parse(JsonSerializer.Serialize(payload, RedisEvents.Json))!));
        return Task.CompletedTask;
    }

    public IReadOnlyList<JsonNode> On(string channel) => _published.Where(p => p.Channel == channel).Select(p => p.Payload).ToList();
}
