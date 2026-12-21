using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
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
public sealed class XapiFactory : WebApplicationFactory<Program>
{
    public FakeProcessApi Papi { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("PAPI:BaseUrl", "http://papi.test");
        builder.UseSetting("PAPI:TimeoutSeconds", "5");
        builder.UseSetting("PAPI:MaxRetries", "0");
        builder.UseSetting("ApiDocs:Enabled", "true");
        builder.ConfigureTestServices(s => s.AddSingleton<IProcessApiClient>(Papi));
    }
}

// Tests mutate the shared fake, so they must not run in parallel with each other.
[Collection(nameof(ApiTests))]
public class ApiTests(XapiFactory factory) : IClassFixture<XapiFactory>
{
    [Fact]
    public async Task Invalid_create_is_rejected_before_calling_papi()
    {
        var before = factory.Papi.Calls;
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/investigations", new { channel = "Sms", content = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(JsonNode.Parse(await response.Content.ReadAsStringAsync())!["errors"]!["Content"]);
        Assert.Equal(before, factory.Papi.Calls);
    }

    [Fact]
    public async Task Create_forwards_to_papi()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/investigations", new { channel = "Sms", content = "hello" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Medium", JsonNode.Parse(await response.Content.ReadAsStringAsync())!["riskLevel"]!.GetValue<string>());
    }

    [Fact]
    public async Task Get_returns_ui_view_or_404()
    {
        var client = factory.CreateClient();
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
            var response = await factory.CreateClient().GetAsync("/api/v1/investigations");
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
        var response = await factory.CreateClient().GetAsync("/api/v1/investigations?limit=1000");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Live_health_and_openapi()
    {
        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        var openApi = await client.GetStringAsync("/openapi/v1.json");
        Assert.Contains("CreateInvestigation", openApi);
        Assert.Contains("GetInvestigation", openApi);
        Assert.Contains("SearchInvestigations", openApi);
    }

    [Fact]
    public void Discovery_is_deterministic()
    {
        var names = EndpointRegistrationExtensions.DiscoverEndpoints(typeof(Program).Assembly).Select(e => e.GetType().FullName).ToList();
        Assert.Equal(3, names.Count);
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
