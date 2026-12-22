using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Horus.BuildingBlocks.Messaging;
using Horus.ProcessApi.Features.Models;
using Horus.ProcessApi.Inference;

namespace Horus.ProcessApi.Tests;

public class ModelCatalogTests
{
    private const long GB = 1L << 30;

    [Theory]
    [InlineData(32, 16, "qwen3:8b")]
    [InlineData(32, 4, "qwen3:4b")]   // memory for 8b but too few cores
    [InlineData(8, 8, "qwen3:4b")]    // the default 8g runtime limit
    [InlineData(5, 4, "llama3.2:3b")]
    [InlineData(3, 2, "qwen3:1.7b")]
    [InlineData(1, 1, "qwen3:1.7b")]  // nothing fits: smallest
    public void Suggests_the_first_model_that_fits(long memoryGb, int cores, string expected) =>
        Assert.Equal(expected, ModelCatalog.Suggest(new SystemSpecs(memoryGb * GB, cores)).Tag);

    [Theory]
    [InlineData("8g", 8 * GB)]
    [InlineData("512m", 512L << 20)]
    [InlineData("1.5G", (long)(1.5 * GB))]
    [InlineData("2gb", 2 * GB)]
    [InlineData("1024", 1024L)]
    public void Parses_docker_sizes(string value, long expected) => Assert.Equal(expected, AiOptions.ParseBytes(value));

    [Theory]
    [InlineData("")]
    [InlineData("lots")]
    [InlineData("-1g")]
    [InlineData("8x")]
    [InlineData("1,5g")] // not a thousands separator: would read as 15 GB
    public void Rejects_bad_sizes(string value) => Assert.Null(AiOptions.ParseBytes(value));

    [Theory]
    [InlineData("qwen3:4b", true)]
    [InlineData("hf.co/bartowski/Llama-3.2-3B-Instruct-GGUF:Q4_K_M", true)]
    [InlineData("mistral", true)]
    [InlineData("qwen3:4b; rm -rf /", false)]
    [InlineData(":4b", false)]
    public void Validates_model_tags(string tag, bool valid) => Assert.Equal(valid, ModelCatalog.TagPattern().IsMatch(tag));

    [Fact]
    public void Untagged_names_normalize_to_latest()
    {
        Assert.Equal("mistral:latest", ModelCatalog.Normalize("mistral"));
        Assert.Equal("qwen3:4b", ModelCatalog.Normalize(" qwen3:4b "));
    }
}

public class OllamaModelRuntimeTests
{
    [Fact]
    public async Task Pull_sums_layer_progress_and_surfaces_errors()
    {
        var runtime = new OllamaModelRuntime(new HttpClient(new NdjsonHandler(
            """{"status":"pulling manifest"}""",
            """{"status":"pulling a","digest":"a","total":100,"completed":40}""",
            """{"status":"pulling b","digest":"b","total":20,"completed":20}""",
            """{"status":"pulling a","digest":"a","total":100,"completed":100}""",
            """{"error":"disk full"}""")) { BaseAddress = new Uri("http://ollama.test/") });

        var seen = new List<PullProgress>();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await foreach (var p in runtime.PullAsync("qwen3:4b", CancellationToken.None)) seen.Add(p);
        });

        Assert.Equal("disk full", ex.Message);
        Assert.Equal(new PullProgress("pulling a", 120, 120), seen[^1]);
        Assert.Equal(new PullProgress("pulling a", 40, 100), seen[1]);
    }

    [Fact]
    public async Task Timeout_is_reported_as_unreachable_not_as_cancellation()
    {
        var runtime = new OllamaModelRuntime(new HttpClient(new TimeoutHandler()) { BaseAddress = new Uri("http://ollama.test/") });

        await Assert.ThrowsAsync<HttpRequestException>(() => runtime.ListAsync(CancellationToken.None));
        await Assert.ThrowsAsync<HttpRequestException>(() => runtime.DeleteAsync("qwen3:4b", CancellationToken.None));
    }

    private sealed class TimeoutHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new TaskCanceledException();
    }

    private sealed class NdjsonHandler(params string[] lines) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(string.Join('\n', lines), Encoding.UTF8, "application/x-ndjson"),
            });
    }
}

// Own fixture (database and fake runtime): the active model is global state.
public class ModelApiTests(PapiFactory factory) : IClassFixture<PapiFactory>
{
    [Fact]
    public async Task Download_activate_and_remove_a_model()
    {
        var client = factory.CreateClient();

        var models = await GetModels(client);
        Assert.Equal("qwen3:4b", models["activeModel"]!.GetValue<string>()); // configured default
        Assert.True(models["runtimeAvailable"]!.GetValue<bool>());
        Assert.True(Model(models, "qwen3:4b")["installed"]!.GetValue<bool>());

        // Download: 202 at once, completes in the background and publishes progress.
        var download = await client.PostAsJsonAsync("/api/v1/models/downloads", new { tag = "qwen3:1.7b" });
        Assert.Equal(HttpStatusCode.Accepted, download.StatusCode);
        await Until(async () => Model(await GetModels(client), "qwen3:1.7b")["installed"]!.GetValue<bool>());
        await Until(() => Task.FromResult(factory.Events.On(RedisRegistration.ModelDownloadChannel)
            .Any(e => e["tag"]!.GetValue<string>() == "qwen3:1.7b" && e["state"]!.GetValue<string>() == "Completed")));

        // Activate it; the old default can then be removed, the active one cannot.
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/v1/models/active", new { tag = "qwen3:1.7b" })).StatusCode);
        Assert.Equal("qwen3:1.7b", (await GetModels(client))["activeModel"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync("/api/v1/models?tag=qwen3:1.7b")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/models?tag=qwen3:4b")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/models?tag=qwen3:4b")).StatusCode);

        // A model that is not installed cannot be activated.
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync("/api/v1/models/active", new { tag = "qwen3:4b" })).StatusCode);
    }

    [Fact]
    public async Task Failed_download_is_published_with_the_runtime_error()
    {
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/v1/models/downloads", new { tag = "missing-model" });

        await Until(() => Task.FromResult(factory.Events.On(RedisRegistration.ModelDownloadChannel)
            .Any(e => e["tag"]!.GetValue<string>() == "missing-model:latest" && e["state"]!.GetValue<string>() == "Failed"
                      && e["error"]!.GetValue<string>().Contains("does not exist"))));
    }

    [Fact]
    public async Task Running_download_can_be_cancelled()
    {
        var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/v1/models/downloads", new { tag = "slow-model:1b" });
        await Until(async () => Model(await GetModels(client), "slow-model:1b")["download"]?["completedBytes"]?.GetValue<long>() == 50);

        Assert.Equal(HttpStatusCode.Accepted, (await client.DeleteAsync("/api/v1/models/downloads?tag=slow-model:1b")).StatusCode);

        await Until(() => Task.FromResult(factory.Events.On(RedisRegistration.ModelDownloadChannel)
            .Any(e => e["tag"]!.GetValue<string>() == "slow-model:1b" && e["state"]!.GetValue<string>() == "Cancelled")));
        Assert.DoesNotContain((await GetModels(client))["models"]!.AsArray(), m => m!["tag"]!.GetValue<string>() == "slow-model:1b");
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/models/downloads?tag=slow-model:1b")).StatusCode);
    }

    [Fact]
    public async Task Invalid_tag_is_400()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/models/downloads", new { tag = "x; rm -rf /" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<JsonNode> GetModels(HttpClient client) => JsonNode.Parse(await client.GetStringAsync("/api/v1/models"))!;

    private static JsonNode Model(JsonNode models, string tag) =>
        models["models"]!.AsArray().Single(m => m!["tag"]!.GetValue<string>() == tag)!;

    private static async Task Until(Func<Task<bool>> condition)
    {
        for (var i = 0; i < 100; i++)
        {
            if (await condition()) return;
            await Task.Delay(100);
        }
        throw new TimeoutException("Condition not met within 10 s.");
    }
}
