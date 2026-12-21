using Horus.ProcessApi;
using Horus.ProcessApi.Inference;

namespace Horus.ProcessApi.Tests;

/// <summary>Test double: no running Ollama needed.</summary>
public sealed class FakeInferenceProvider : IInferenceProvider
{
    public RiskLevel Risk { get; set; } = RiskLevel.Medium;
    public bool Fail { get; set; }
    public InferenceRequest? LastRequest { get; private set; }

    public Task<ModelAssessment> AssessAsync(InferenceRequest request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        if (Fail) throw new HttpRequestException("model down");
        return Task.FromResult(new ModelAssessment("fake", "fake:1", "phishing", Risk, ["urgency"], "Fake summary."));
    }

    public Task<bool> IsReadyAsync(CancellationToken cancellationToken) => Task.FromResult(!Fail);
}
