using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Horus.BuildingBlocks.Endpoints;
using Horus.BuildingBlocks.Messaging;
using Horus.ProcessApi.Features.Models;
using Horus.ProcessApi.Inference;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Horus.ProcessApi.Tests;

/// <summary>
/// PAPI against a real PostgreSQL (Testcontainers; needs Docker) with the model faked.
/// Covers EF Core writes, migrations and the Dapper read SQL.
/// </summary>
public sealed class PapiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public FakeInferenceProvider Inference { get; } = new();
    public FakeEventPublisher Events { get; } = new();
    public FakeModelRuntime Models { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:PostgreSQL", _db.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("AI:BaseUrl", "http://ollama.test");
        builder.UseSetting("AI:Model", "qwen3");
        builder.UseSetting("AI:ModelVersion", "4b");
        builder.UseSetting("ApiDocs:Enabled", "true");
        builder.UseSetting("ConnectionStrings:Redis", "redis.test:6379");
        builder.ConfigureTestServices(s => s
            .AddSingleton<IInferenceProvider>(Inference)
            .AddSingleton<IEventPublisher>(Events)
            .AddSingleton<IModelRuntime>(Models));
    }

    public Task InitializeAsync() => _db.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _db.DisposeAsync();
    }
}

public class ApiTests(PapiFactory factory) : IClassFixture<PapiFactory>
{
    [Fact]
    public async Task Create_persists_and_get_returns_the_analysis()
    {
        var client = factory.CreateClient();
        var created = await client.PostAsJsonAsync("/api/v1/investigations",
            new { channel = "Sms", content = "Your GCash will be suspended. Verify OTP at bit.ly/gc" });

        Assert.Equal(HttpStatusCode.Accepted, created.StatusCode);
        var body = JsonNode.Parse(await created.Content.ReadAsStringAsync())!;
        Assert.Equal("Pending", body["status"]!.GetValue<string>());
        Assert.Equal($"/api/v1/investigations/{body["id"]}", created.Headers.Location!.ToString());

        // The background worker completes it.
        var json = await PollUntilSettled(client, body["id"]!.GetValue<Guid>());
        Assert.Equal("Completed", json["status"]!.GetValue<string>());
        Assert.Equal("Medium", json["riskLevel"]!.GetValue<string>());
        Assert.Equal("1.0", json["analysis"]!["contractVersion"]!.GetValue<string>());
        Assert.Equal("fake", json["analysis"]!["model"]!["provider"]!.GetValue<string>());
        Assert.NotEmpty(json["analysis"]!["findings"]!.AsArray());
        Assert.Contains(factory.Events.On(RedisRegistration.InvestigationSettledChannel),
            e => e["id"]!.GetValue<Guid>() == body["id"]!.GetValue<Guid>() && e["status"]!.GetValue<string>() == "Completed");
    }

    private static async Task<JsonNode> PollUntilSettled(HttpClient client, Guid id)
    {
        for (var i = 0; i < 100; i++)
        {
            var json = JsonNode.Parse(await client.GetStringAsync($"/api/v1/investigations/{id}"))!;
            if (json["status"]!.GetValue<string>() != "Pending") return json;
            await Task.Delay(100);
        }
        throw new TimeoutException($"Investigation {id} still Pending after 10 s.");
    }

    [Fact]
    public async Task Search_matches_content_and_treats_wildcards_literally()
    {
        var client = factory.CreateClient();
        var token = Guid.NewGuid().ToString("N");
        await client.PostAsJsonAsync("/api/v1/investigations", new { channel = "Email", content = $"invoice {token} 100% due" });

        var hit = JsonNode.Parse(await client.GetStringAsync($"/api/v1/investigations?term={token}&channel=Email"))!["items"]!.AsArray();
        var wrongChannel = JsonNode.Parse(await client.GetStringAsync($"/api/v1/investigations?term={token}&channel=Sms"))!["items"]!.AsArray();
        var wildcard = JsonNode.Parse(await client.GetStringAsync("/api/v1/investigations?term=%25_%25"))!["items"]!.AsArray();

        Assert.Single(hit);
        Assert.Empty(wrongChannel);
        Assert.Empty(wildcard);
    }

    [Fact]
    public async Task Unknown_id_is_404()
    {
        var response = await factory.CreateClient().GetAsync($"/api/v1/investigations/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_request_returns_validation_problem()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/investigations", new { channel = "Sms", content = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        Assert.NotNull(json["errors"]!["Content"]);
        Assert.NotNull(json["traceId"]);
    }

    [Fact]
    public async Task Health_and_docs_are_exposed()
    {
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal("Healthy", await client.GetStringAsync("/health/ready"));

        var openApi = await client.GetStringAsync("/openapi/v1.json");
        Assert.Contains("CreateInvestigation", openApi);
        Assert.Contains("GetInvestigation", openApi);
        Assert.Contains("SearchInvestigations", openApi);
    }

    [Fact]
    public void Endpoint_discovery_is_deterministic()
    {
        var names = EndpointRegistrationExtensions.DiscoverEndpoints(typeof(Program).Assembly).Select(e => e.GetType().FullName).ToList();
        Assert.Equal(8, names.Count);
        Assert.Equal(names.Order(StringComparer.Ordinal), names);
    }
}

public class AiOptionsTests
{
    [Fact]
    public void Valid_options_pass() =>
        Assert.True(new AiOptionsValidator().Validate(Valid()).IsValid);

    [Theory]
    [InlineData("BaseUrl", "not-a-url")]
    [InlineData("BaseUrl", "")]
    [InlineData("Provider", "openai")]
    [InlineData("Model", "")]
    [InlineData("ModelVersion", "")]
    [InlineData("TimeoutSeconds", "0")]
    public void Invalid_option_is_rejected_and_named(string key, string value)
    {
        var options = Valid();
        var property = typeof(AiOptions).GetProperty(key)!;
        property.SetValue(options, property.PropertyType == typeof(int) ? int.Parse(value) : value);

        var result = new Horus.BuildingBlocks.Validation.FluentValidateOptions<AiOptions>("AI", new AiOptionsValidator()).Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains($"AI:{key}", result.FailureMessage);
    }

    [Fact]
    public void Missing_configuration_fails_startup()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Testing"));
        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains("ConnectionStrings:PostgreSQL", ex.ToString());
    }

    private static AiOptions Valid() => new()
    {
        Provider = "ollama", BaseUrl = "http://ai:11434", Model = "qwen3", ModelVersion = "4b", TimeoutSeconds = 60, MaxRetries = 1,
    };
}
