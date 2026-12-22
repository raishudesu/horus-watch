using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Horus.BackendApi.Features.Investigations;
using Horus.BuildingBlocks.Hosting;
using Horus.BuildingBlocks.Http;
using Horus.BuildingBlocks.Validation;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Horus.BackendApi.ProcessApi;

/// <summary>XAPI's only backend. XAPI owns no data and never talks to the database or the model runtime.</summary>
public interface IProcessApiClient
{
    Task<PapiCreated> CreateInvestigationAsync(PapiCreateInvestigation request, CancellationToken cancellationToken);

    /// <returns>Null when PAPI returns 404.</returns>
    Task<PapiInvestigation?> GetInvestigationAsync(Guid id, CancellationToken cancellationToken);

    Task<PapiSearchResult> SearchInvestigationsAsync(string? term, InvestigationChannel? channel, int limit, CancellationToken cancellationToken);

    Task<PapiModels> GetModelsAsync(CancellationToken cancellationToken);

    Task<PapiOutcome> DownloadModelAsync(string tag, CancellationToken cancellationToken);

    Task<PapiOutcome> CancelModelDownloadAsync(string tag, CancellationToken cancellationToken);

    Task<PapiOutcome> SetActiveModelAsync(string tag, CancellationToken cancellationToken);

    Task<PapiOutcome> DeleteModelAsync(string tag, CancellationToken cancellationToken);
}

public sealed class ProcessApiClient(HttpClient http) : IProcessApiClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public async Task<PapiCreated> CreateInvestigationAsync(PapiCreateInvestigation request, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync("api/v1/investigations", request, Json, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await Read<PapiCreated>(response, cancellationToken);
    }

    public async Task<PapiInvestigation?> GetInvestigationAsync(Guid id, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync($"api/v1/investigations/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await Read<PapiInvestigation>(response, cancellationToken);
    }

    public async Task<PapiSearchResult> SearchInvestigationsAsync(
        string? term, InvestigationChannel? channel, int limit, CancellationToken cancellationToken)
    {
        var query = $"limit={limit}";
        if (!string.IsNullOrWhiteSpace(term)) query += $"&term={Uri.EscapeDataString(term)}";
        if (channel is not null) query += $"&channel={channel}";

        using var response = await http.GetAsync($"api/v1/investigations?{query}", cancellationToken);
        response.EnsureSuccessStatusCode();
        return await Read<PapiSearchResult>(response, cancellationToken);
    }

    public async Task<PapiModels> GetModelsAsync(CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync("api/v1/models", cancellationToken);
        response.EnsureSuccessStatusCode();
        return await Read<PapiModels>(response, cancellationToken);
    }

    public async Task<PapiOutcome> DownloadModelAsync(string tag, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync("api/v1/models/downloads", new { tag }, Json, cancellationToken);
        return await Outcome(response, cancellationToken);
    }

    public async Task<PapiOutcome> CancelModelDownloadAsync(string tag, CancellationToken cancellationToken)
    {
        using var response = await http.DeleteAsync($"api/v1/models/downloads?tag={Uri.EscapeDataString(tag)}", cancellationToken);
        return await Outcome(response, cancellationToken);
    }

    public async Task<PapiOutcome> SetActiveModelAsync(string tag, CancellationToken cancellationToken)
    {
        using var response = await http.PutAsJsonAsync("api/v1/models/active", new { tag }, Json, cancellationToken);
        return await Outcome(response, cancellationToken);
    }

    public async Task<PapiOutcome> DeleteModelAsync(string tag, CancellationToken cancellationToken)
    {
        using var response = await http.DeleteAsync($"api/v1/models?tag={Uri.EscapeDataString(tag)}", cancellationToken);
        return await Outcome(response, cancellationToken);
    }

    // 404/409 carry a message for the operator; anything else unexpected is a PAPI fault (503 via the exception handler).
    private static async Task<PapiOutcome> Outcome(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict)
        {
            var problem = await response.Content.ReadFromJsonAsync<Problem>(Json, cancellationToken);
            return new PapiOutcome((int)response.StatusCode, problem?.Title);
        }
        response.EnsureSuccessStatusCode();
        return new PapiOutcome((int)response.StatusCode, null);
    }

    private sealed record Problem(string? Title);

    private static async Task<T> Read<T>(HttpResponseMessage response, CancellationToken cancellationToken) =>
        await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken) ?? throw new JsonException("Empty response from PAPI.");
}

public sealed class ProcessApiOptions
{
    public const string Section = "PAPI";
    public string BaseUrl { get; set; } = "";
    public int TimeoutSeconds { get; set; }
    public int MaxRetries { get; set; }
}

public sealed class ProcessApiOptionsValidator : AbstractValidator<ProcessApiOptions>
{
    public ProcessApiOptionsValidator()
    {
        RuleFor(o => o.BaseUrl).MustBeAbsoluteHttpUrl();
        RuleFor(o => o.TimeoutSeconds).InclusiveBetween(1, 900);
        RuleFor(o => o.MaxRetries).InclusiveBetween(0, 5);
    }
}

/// <summary>PAPI liveness. Without PAPI, XAPI can serve nothing.</summary>
public sealed class ProcessApiHealthCheck(IHttpClientFactory factory, IOptions<ProcessApiOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        using var http = factory.CreateClient();
        using var response = await http.GetAsync(new Uri(new Uri(options.Value.BaseUrl), "health/live"), cancellationToken);
        return response.IsSuccessStatusCode ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy($"PAPI returned {(int)response.StatusCode}.");
    }
}

public static class ProcessApiRegistration
{
    public static WebApplicationBuilder AddProcessApi(this WebApplicationBuilder builder)
    {
        builder.Services.AddValidatedOptions<ProcessApiOptions, ProcessApiOptionsValidator>(ProcessApiOptions.Section);

        // POST /investigations persists data on PAPI and model commands change state, so only safe methods (GET) are retried.
        builder.Services.AddHttpClient<IProcessApiClient, ProcessApiClient>((sp, http) =>
                http.BaseAddress = new Uri(sp.GetRequiredService<IOptions<ProcessApiOptions>>().Value.BaseUrl.TrimEnd('/') + "/"))
            .AddConfiguredResilience(sp =>
            {
                var o = sp.GetRequiredService<IOptions<ProcessApiOptions>>().Value;
                return (o.TimeoutSeconds, o.MaxRetries);
            }, retryUnsafeMethods: false);

        builder.Services.AddHealthChecks().AddCheck<ProcessApiHealthCheck>("papi", tags: [HorusHostingExtensions.ReadyTag], timeout: TimeSpan.FromSeconds(5));
        return builder;
    }
}
