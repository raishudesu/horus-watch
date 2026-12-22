using Horus.ProcessApi.Inference;

namespace Horus.ProcessApi.Features.Models;

public static class ModelsRegistration
{
    public static WebApplicationBuilder AddModels(this WebApplicationBuilder builder)
    {
        // No resilience pipeline: pulls run for minutes and are not retried; OllamaModelRuntime times its quick calls itself.
        builder.Services.AddHttpClient<IModelRuntime, OllamaModelRuntime>(InferenceRegistration.ConfigureOllama)
            .ConfigureHttpClient(c => c.Timeout = Timeout.InfiniteTimeSpan);
        builder.Services.AddSingleton<ModelDownloads>();
        return builder;
    }
}
