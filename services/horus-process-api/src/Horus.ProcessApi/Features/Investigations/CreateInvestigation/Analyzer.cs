using Horus.ProcessApi.Inference;

namespace Horus.ProcessApi.Features.Investigations.CreateInvestigation;

/// <summary>
/// Analysis pipeline: deterministic extraction and rules, then model assessment. The model can raise the
/// overall risk but never removes rule findings. If the model fails, the rule-only result is returned.
/// </summary>
public static class Analyzer
{
    public const string ModelUnavailable = "Model assessment unavailable; result is based on deterministic rules only.";

    public static async Task<Analysis> AnalyzeAsync(
        IInferenceProvider inference, ILogger logger, Channel channel, string content, CancellationToken cancellationToken)
    {
        var indicators = IndicatorExtractor.Extract(content);
        var findings = RiskRules.Evaluate(content, indicators).ToList();

        ModelAssessment? model = null;
        string? modelError = null;
        try
        {
            model = await inference.AssessAsync(new InferenceRequest(channel, content), cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Model inference failed; returning deterministic analysis only");
            modelError = ModelUnavailable;
        }

        var risk = findings.Select(f => f.Severity).Append(model?.RiskLevel ?? RiskLevel.Undetermined).Max();
        return new Analysis(Analysis.CurrentContractVersion, risk, indicators, findings, model, modelError);
    }
}
