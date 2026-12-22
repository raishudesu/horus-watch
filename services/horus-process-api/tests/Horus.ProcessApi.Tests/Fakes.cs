using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Horus.BuildingBlocks.Messaging;
using Horus.ProcessApi.Features.Models;
using Horus.ProcessApi.Inference;

namespace Horus.ProcessApi.Tests;

public sealed class FixedModel(string tag) : IActiveModel
{
    public Task<string> GetAsync(CancellationToken cancellationToken) => Task.FromResult(tag);
}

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

/// <summary>In-memory model host. A pull of a tag starting with "missing" fails like an unknown model; "slow" ones never finish.</summary>
public sealed class FakeModelRuntime : IModelRuntime
{
    private readonly ConcurrentDictionary<string, long> _installed = new() { ["qwen3:4b"] = 2_500_000_000 };

    public Task<IReadOnlyList<InstalledModel>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<InstalledModel>>(_installed.Select(m => new InstalledModel(m.Key, m.Value, DateTimeOffset.UtcNow)).ToList());

    public async IAsyncEnumerable<PullProgress> PullAsync(string tag, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Yield();
        if (tag.StartsWith("missing")) throw new InvalidOperationException("pull model manifest: file does not exist");
        yield return new PullProgress("pulling manifest", 0, 0);
        yield return new PullProgress("pulling abc", 50, 100);
        if (tag.StartsWith("slow")) await Task.Delay(Timeout.Infinite, cancellationToken);
        yield return new PullProgress("pulling abc", 100, 100);
        _installed[tag] = 100;
        yield return new PullProgress("success", 100, 100);
    }

    public Task<bool> DeleteAsync(string tag, CancellationToken cancellationToken) => Task.FromResult(_installed.TryRemove(tag, out _));
}
