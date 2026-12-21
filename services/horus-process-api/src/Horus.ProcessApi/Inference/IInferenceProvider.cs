namespace Horus.ProcessApi.Inference;

/// <summary>Provider-neutral model inference. Swap Ollama for another runtime by adding an implementation.</summary>
public interface IInferenceProvider
{
    Task<ModelAssessment> AssessAsync(InferenceRequest request, CancellationToken cancellationToken);

    /// <summary>True when the runtime is reachable and the configured model is available.</summary>
    Task<bool> IsReadyAsync(CancellationToken cancellationToken);
}

public sealed record InferenceRequest(Channel Channel, string Content);

/// <summary>Model output after strict validation. A hypothesis, not evidence.</summary>
public sealed record ModelAssessment(
    string Provider,
    string Model,
    string Category,
    RiskLevel RiskLevel,
    IReadOnlyList<string> Tactics,
    string Summary);
