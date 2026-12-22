using System.Net.Http.Headers;
using Horus.BuildingBlocks.Hosting;
using Horus.BuildingBlocks.Http;
using Horus.BuildingBlocks.Validation;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Horus.ProcessApi.Inference;

public static class InferenceRegistration
{
    public static WebApplicationBuilder AddInference(this WebApplicationBuilder builder)
    {
        builder.Services.AddValidatedOptions<AiOptions, AiOptionsValidator>(AiOptions.Section);
        builder.Services.AddSingleton<IActiveModel, StoredActiveModel>();

        // Inference is a pure function of its input, so retrying it is safe.
        builder.Services.AddHttpClient<IInferenceProvider, OllamaInferenceProvider>(ConfigureOllama)
            .AddConfiguredResilience(sp =>
            {
                var ai = sp.GetRequiredService<IOptions<AiOptions>>().Value;
                return (ai.TimeoutSeconds, ai.MaxRetries);
            });

        builder.Services.AddHealthChecks().AddCheck<InferenceHealthCheck>(
            "ai", failureStatus: HealthStatus.Degraded, tags: [HorusHostingExtensions.ReadyTag], timeout: TimeSpan.FromSeconds(5));
        return builder;
    }

    /// <summary>Base address and optional bearer token of the model host, shared by every Ollama client.</summary>
    public static void ConfigureOllama(IServiceProvider sp, HttpClient http)
    {
        var ai = sp.GetRequiredService<IOptions<AiOptions>>().Value;
        http.BaseAddress = new Uri(ai.BaseUrl.TrimEnd('/') + "/");
        if (!string.IsNullOrEmpty(ai.ApiKey))
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ai.ApiKey);
    }
}

/// <summary>
/// Degraded, not Unhealthy, when the model is down: PAPI still returns deterministic analysis without it.
/// </summary>
public sealed class InferenceHealthCheck(IInferenceProvider inference) : IHealthCheck
{
    // Exceptions and timeouts map to the registration's failureStatus (Degraded).
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        await inference.IsReadyAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Degraded("Model runtime reachable but the active model is not downloaded.");
}
