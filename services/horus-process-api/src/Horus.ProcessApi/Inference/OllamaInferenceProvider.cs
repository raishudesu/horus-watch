using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Horus.ProcessApi.Inference;

/// <summary>Ollama /api/chat implementation. The only place that knows Ollama's wire format.</summary>
public sealed class OllamaInferenceProvider(HttpClient http, IActiveModel activeModel, TimeProvider clock) : IInferenceProvider
{
    public const string ProviderName = "ollama";

    public async Task<ModelAssessment> AssessAsync(InferenceRequest request, CancellationToken cancellationToken)
    {
        var model = await activeModel.GetAsync(cancellationToken);
        var body = new JsonObject
        {
            ["model"] = model,
            ["stream"] = false,
            ["think"] = false,
            ["format"] = AssessmentPrompt.OutputSchema.DeepClone(),
            ["options"] = new JsonObject { ["temperature"] = 0 },
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = AssessmentPrompt.System },
                new JsonObject { ["role"] = "user", ["content"] = AssessmentPrompt.UserMessage(request, Today()) }),
        };

        using var response = await http.PostAsJsonAsync("api/chat", body, cancellationToken);
        response.EnsureSuccessStatusCode();
        var chat = await response.Content.ReadFromJsonAsync<ChatResponse>(cancellationToken)
                   ?? throw new JsonException("Empty response from Ollama.");
        return AssessmentPrompt.Parse(chat.Message?.Content ?? "", ProviderName, model);
    }

    public async Task<bool> IsReadyAsync(CancellationToken cancellationToken)
    {
        var model = await activeModel.GetAsync(cancellationToken);
        var tags = await http.GetFromJsonAsync<TagsResponse>("api/tags", cancellationToken);
        return tags?.Models?.Any(m => m.Name == model) == true;
    }

    // Philippine time (UTC+8, no DST): the date a local recipient sees on the message.
    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(8)).DateTime);

    private sealed record ChatResponse(ChatMessage? Message);
    private sealed record ChatMessage(string? Content);
    private sealed record TagsResponse(List<TagModel>? Models);
    private sealed record TagModel(string Name);
}
