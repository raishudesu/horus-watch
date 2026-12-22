using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Runtime.CompilerServices;
using Horus.BackendApi.Features.Investigations;
using Horus.BackendApi.Features.Models;
using Horus.BuildingBlocks.Messaging;
using Horus.BackendApi.ProcessApi;
using Horus.BuildingBlocks.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Horus.BackendApi.Tests;

/// <summary>XAPI with PAPI faked: routing, validation, error mapping, discovery, docs.</summary>
public class XapiFactory : WebApplicationFactory<Program>
{
    public FakeProcessApi Papi { get; } = new();
    public FakeEventStream Events { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("PAPI:BaseUrl", "http://papi.test");
        builder.UseSetting("PAPI:TimeoutSeconds", "5");
        builder.UseSetting("PAPI:MaxRetries", "0");
        builder.UseSetting("ApiDocs:Enabled", "true");
        builder.UseSetting("Auth:Username", Username);
        builder.UseSetting("Auth:Password", Password);
        builder.UseSetting("Auth:SigningKey", "test-signing-key-0123456789-0123456789");
        builder.UseSetting("RateLimits:LoginPerMinute", LoginPerMinute.ToString());
        builder.UseSetting("RateLimits:SubmitPerMinute", "1000");
        builder.UseSetting("ConnectionStrings:Redis", "redis.test:6379");
        builder.ConfigureTestServices(s => s
            .AddSingleton<IProcessApiClient>(Papi)
            .AddSingleton<IEventStream>(Events));
    }

    public const string Username = "operator";
    public const string Password = "correct-horse-battery";
    protected virtual int LoginPerMinute => 1000;

    /// <summary>A client that logged in through the real token endpoint.</summary>
    public async Task<HttpClient> AuthorizedClientAsync()
    {
        var client = CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/token", new { username = Username, password = Password });
        login.EnsureSuccessStatusCode();
        var token = JsonNode.Parse(await login.Content.ReadAsStringAsync())!["accessToken"]!.GetValue<string>();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}

/// <summary>Yields the subscribed marker, then the event queued for a channel once, then ends the stream (the real one runs until the client disconnects).</summary>
public sealed class FakeEventStream : IEventStream
{
    public Dictionary<string, object> Next { get; } = new();

    /// <summary>The subscription becomes active when this completes.</summary>
    public Task Subscribed { get; set; } = Task.CompletedTask;

    public async IAsyncEnumerable<T?> SubscribeAsync<T>(string channel, [EnumeratorCancellation] CancellationToken cancellationToken) where T : class
    {
        await Subscribed;
        yield return null;
        if (Next.TryGetValue(channel, out var next)) yield return (T)next;
    }
}

/// <summary>Same app with a login limit low enough to hit in a test.</summary>
public sealed class StrictLoginXapiFactory : XapiFactory
{
    protected override int LoginPerMinute => 2;
}

// Tests mutate the shared fake, so they must not run in parallel with each other.
[Collection(nameof(ApiTests))]
public class ApiTests(XapiFactory factory) : IClassFixture<XapiFactory>
{
    [Fact]
    public async Task Invalid_create_is_rejected_before_calling_papi()
    {
        var before = factory.Papi.Calls;
        var response = await (await factory.AuthorizedClientAsync()).PostAsJsonAsync("/api/v1/investigations", new { channel = "Sms", content = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(JsonNode.Parse(await response.Content.ReadAsStringAsync())!["errors"]!["Content"]);
        Assert.Equal(before, factory.Papi.Calls);
    }

    [Fact]
    public async Task Create_forwards_to_papi()
    {
        var response = await (await factory.AuthorizedClientAsync()).PostAsJsonAsync("/api/v1/investigations", new { channel = "Sms", content = "hello" });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("Medium", JsonNode.Parse(await response.Content.ReadAsStringAsync())!["riskLevel"]!.GetValue<string>());
    }

    [Fact]
    public async Task Get_returns_ui_view_or_404()
    {
        var client = await factory.AuthorizedClientAsync();
        factory.Papi.Investigation = FakeProcessApi.Sample();
        var json = JsonNode.Parse(await client.GetStringAsync($"/api/v1/investigations/{Guid.NewGuid()}"))!;
        Assert.NotNull(json["ruleFindings"]);
        Assert.Null(json["analysis"]); // PAPI's nested shape is not leaked

        factory.Papi.Investigation = null;
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/investigations/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Papi_outage_is_503_problem()
    {
        factory.Papi.Down = true;
        try
        {
            var response = await (await factory.AuthorizedClientAsync()).GetAsync("/api/v1/investigations");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.NotNull(JsonNode.Parse(await response.Content.ReadAsStringAsync())!["traceId"]);
        }
        finally
        {
            factory.Papi.Down = false;
        }
    }

    [Fact]
    public async Task Search_out_of_range_limit_is_400()
    {
        var response = await (await factory.AuthorizedClientAsync()).GetAsync("/api/v1/investigations?limit=1000");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Live_health_and_openapi_need_no_token()
    {
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        var openApi = await client.GetStringAsync("/openapi/v1.json");
        Assert.Contains("CreateInvestigation", openApi);
        Assert.Contains("GetInvestigation", openApi);
        Assert.Contains("SearchInvestigations", openApi);
    }

    [Fact]
    public async Task Events_stream_settled_investigations_as_sse()
    {
        var id = Guid.NewGuid();
        factory.Events.Next[RedisRegistration.InvestigationSettledChannel] =
            new Features.Investigations.SubscribeInvestigations.Response(id, InvestigationStatus.Completed);
        var client = await factory.AuthorizedClientAsync();

        using var response = await client.GetAsync("/api/v1/investigations/events", HttpCompletionOption.ResponseHeadersRead);

        Assert.Equal("text/event-stream", response.Content.Headers.ContentType!.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.StartsWith("event: ready", body);
        Assert.Contains("event: settled", body);
        Assert.Contains($"\"id\":\"{id}\"", body);
        Assert.Contains("\"status\":\"Completed\"", body);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/v1/investigations/events")).StatusCode);
    }

    [Fact]
    public async Task Ready_waits_for_the_subscription_and_a_failed_one_is_503()
    {
        var client = await factory.AuthorizedClientAsync();
        var subscribed = new TaskCompletionSource();
        factory.Events.Subscribed = subscribed.Task;
        try
        {
            var pending = client.GetAsync("/api/v1/investigations/events", HttpCompletionOption.ResponseHeadersRead);
            await Task.Delay(200);
            Assert.False(pending.IsCompleted); // a "connected" client would re-read too early
            subscribed.SetResult();
            using var response = await pending;
            Assert.StartsWith("event: ready", await response.Content.ReadAsStringAsync());

            factory.Events.Subscribed = Task.FromException(
                new StackExchange.Redis.RedisException("down"));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/v1/investigations/events")).StatusCode);
        }
        finally
        {
            factory.Events.Subscribed = Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Model_download_progress_streams_as_sse()
    {
        factory.Events.Next[RedisRegistration.ModelDownloadChannel] = new Features.Models.SubscribeModelDownloads.Response(
            "qwen3:8b", ModelDownloadState.Downloading, "pulling abc", 50, 100, null);

        using var response = await (await factory.AuthorizedClientAsync()).GetAsync("/api/v1/models/downloads/events", HttpCompletionOption.ResponseHeadersRead);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Contains("event: download", body);
        Assert.Contains("\"state\":\"Downloading\"", body);
        Assert.Contains("\"completedBytes\":50", body);
    }

    [Fact]
    public async Task Model_commands_pass_papi_conflicts_through_and_validate_tags()
    {
        var client = await factory.AuthorizedClientAsync();

        var conflict = await client.DeleteAsync("/api/v1/models?tag=qwen3:4b");
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(FakeProcessApi.InUse, JsonNode.Parse(await conflict.Content.ReadAsStringAsync())!["title"]!.GetValue<string>());

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/models?tag=qwen3:1.7b")).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/v1/models/downloads", new { tag = "qwen3:8b" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/v1/models/downloads?tag=qwen3:8b")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/models/downloads", new { tag = "../../etc" })).StatusCode);
        Assert.Equal("qwen3:4b", JsonNode.Parse(await client.GetStringAsync("/api/v1/models"))!["activeModel"]!.GetValue<string>());
    }

    [Fact]
    public void Discovery_is_deterministic()
    {
        var names = EndpointRegistrationExtensions.DiscoverEndpoints(typeof(Program).Assembly).Select(e => e.GetType().FullName).ToList();
        Assert.Equal(12, names.Count);
        Assert.Equal(names.Order(StringComparer.Ordinal), names);
    }

    [Fact]
    public void Missing_configuration_fails_startup()
    {
        using var bare = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Testing"));
        var ex = Assert.ThrowsAny<Exception>(() => bare.CreateClient());
        Assert.Contains("PAPI:BaseUrl", ex.ToString());
    }
}

public class AuthTests(XapiFactory factory) : IClassFixture<XapiFactory>
{
    [Theory]
    [InlineData("GET", "/api/v1/investigations")]
    [InlineData("GET", "/api/v1/investigations/0197f0a0-0000-7000-8000-000000000000")]
    [InlineData("POST", "/api/v1/investigations")]
    public async Task Investigation_endpoints_require_a_token(string method, string path)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = JsonContent.Create(new { channel = "Sms", content = "hi" }) };
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_is_401_problem()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/token", new { username = XapiFactory.Username, password = "wrong-password-123" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Wrong username or password.", JsonNode.Parse(await response.Content.ReadAsStringAsync())!["title"]!.GetValue<string>());
    }

    [Fact]
    public async Task Login_returns_a_token_that_works()
    {
        var client = await factory.AuthorizedClientAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/investigations")).StatusCode);
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        var forged = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().CreateToken(new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
        {
            Issuer = "horus-backend-api",
            Audience = "horus-web-app",
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new(new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(new byte[32]), "HS256"),
        });
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", forged);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/investigations")).StatusCode);
    }

    [Fact]
    public void Weak_auth_configuration_fails_startup()
    {
        using var weak = factory.WithWebHostBuilder(b => b.UseSetting("Auth:SigningKey", "short"));
        var ex = Assert.ThrowsAny<Exception>(() => weak.CreateClient());
        Assert.Contains("Auth:SigningKey", ex.ToString());
    }
}

public class AuthDisabledTests(XapiFactory factory) : IClassFixture<XapiFactory>
{
    [Fact]
    public async Task Status_reports_enabled_by_default() =>
        Assert.True(JsonNode.Parse(await factory.CreateClient().GetStringAsync("/api/v1/auth/status"))!["enabled"]!.GetValue<bool>());

    [Fact]
    public async Task Disabled_auth_opens_endpoints_and_needs_no_auth_settings()
    {
        // Empty credentials and key: they are only validated when auth is on.
        using var open = factory.WithWebHostBuilder(b => b
            .UseSetting("Auth:Enabled", "false")
            .UseSetting("Auth:Username", "")
            .UseSetting("Auth:Password", "")
            .UseSetting("Auth:SigningKey", ""));
        var client = open.CreateClient();

        Assert.False(JsonNode.Parse(await client.GetStringAsync("/api/v1/auth/status"))!["enabled"]!.GetValue<bool>());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/investigations")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync("/api/v1/auth/token", new { username = "a", password = "b" })).StatusCode);
    }
}

public class LoginRateLimitTests(StrictLoginXapiFactory factory) : IClassFixture<StrictLoginXapiFactory>
{
    [Fact]
    public async Task Repeated_logins_are_throttled_with_429_problem()
    {
        var client = factory.CreateClient();
        HttpResponseMessage? last = null;
        for (var i = 0; i < 3; i++)
            last = await client.PostAsJsonAsync("/api/v1/auth/token", new { username = "x", password = "y" });

        Assert.Equal(HttpStatusCode.TooManyRequests, last!.StatusCode);
        Assert.NotNull(last.Headers.RetryAfter);
        Assert.Equal(429, JsonNode.Parse(await last.Content.ReadAsStringAsync())!["status"]!.GetValue<int>());
    }
}

/// <summary>The real typed client and resilience pipeline against a stub PAPI.</summary>
public class ProcessApiClientTests
{
    [Fact]
    public async Task Post_is_never_retried_but_get_is()
    {
        var (client, stub) = Build(HttpStatusCode.ServiceUnavailable, maxRetries: 1);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.CreateInvestigationAsync(new PapiCreateInvestigation(Features.Investigations.InvestigationChannel.Sms, "x"), CancellationToken.None));
        Assert.Equal(1, stub.Calls);

        await Assert.ThrowsAsync<HttpRequestException>(() => client.SearchInvestigationsAsync(null, null, 10, CancellationToken.None));
        Assert.Equal(1 + 2, stub.Calls);
    }

    [Fact]
    public async Task Not_found_maps_to_null_and_query_is_encoded()
    {
        var (client, stub) = Build(HttpStatusCode.NotFound, maxRetries: 0);

        Assert.Null(await client.GetInvestigationAsync(Guid.NewGuid(), CancellationToken.None));
        await Assert.ThrowsAsync<HttpRequestException>(() => client.SearchInvestigationsAsync("a&b c", null, 5, CancellationToken.None));
        Assert.Equal("?limit=5&term=a%26b%20c", stub.LastUri!.Query);
    }

    private static (IProcessApiClient, StubHandler) Build(HttpStatusCode status, int maxRetries)
    {
        var stub = new StubHandler(status);
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PAPI:BaseUrl"] = "http://papi.test",
            ["PAPI:TimeoutSeconds"] = "5",
            ["PAPI:MaxRetries"] = maxRetries.ToString(),
        });
        builder.AddProcessApi();
        builder.Services.AddHttpClient(nameof(IProcessApiClient)).ConfigurePrimaryHttpMessageHandler(() => stub);
        return (builder.Build().Services.GetRequiredService<IProcessApiClient>(), stub);
    }

    private sealed class StubHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public Uri? LastUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            LastUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status));
        }
    }
}
