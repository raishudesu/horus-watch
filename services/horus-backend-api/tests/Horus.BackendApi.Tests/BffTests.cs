using Horus.BackendApi.Features.Investigations;
using Horus.BackendApi.ProcessApi;

namespace Horus.BackendApi.Tests;

/// <summary>Test double for PAPI. Throws when <see cref="Down"/> is set, like an unreachable service.</summary>
public sealed class FakeProcessApi : IProcessApiClient
{
    public bool Down { get; set; }
    public PapiInvestigation? Investigation { get; set; }
    public int Calls { get; private set; }

    public Task<PapiCreated> CreateInvestigationAsync(PapiCreateInvestigation request, CancellationToken cancellationToken) =>
        Respond(() => new PapiCreated(Guid.NewGuid(), InvestigationStatus.Completed, RiskLevel.Medium));

    public Task<PapiInvestigation?> GetInvestigationAsync(Guid id, CancellationToken cancellationToken) =>
        Respond(() => Investigation);

    public Task<PapiSearchResult> SearchInvestigationsAsync(string? term, InvestigationChannel? channel, int limit, CancellationToken cancellationToken) =>
        Respond(() => new PapiSearchResult([]));

    public const string InUse = "This model is in use.";

    public Task<PapiModels> GetModelsAsync(CancellationToken cancellationToken) =>
        Respond(() => new PapiModels("qwen3:4b", "qwen3:4b", new PapiSystemSpecs(8L << 30, 8), true,
            [new PapiModelItem("qwen3:4b", "Default.", 1, 1, true, true, 1, true, true, null)]));

    public Task<PapiOutcome> DownloadModelAsync(string tag, CancellationToken cancellationToken) => Respond(() => new PapiOutcome(202, null));

    public Task<PapiOutcome> CancelModelDownloadAsync(string tag, CancellationToken cancellationToken) =>
        Respond(() => new PapiOutcome(404, "This model is not downloading."));

    public Task<PapiOutcome> SetActiveModelAsync(string tag, CancellationToken cancellationToken) => Respond(() => new PapiOutcome(200, null));

    // The active model (qwen3:4b) is protected, like PAPI does.
    public Task<PapiOutcome> DeleteModelAsync(string tag, CancellationToken cancellationToken) =>
        Respond(() => tag == "qwen3:4b" ? new PapiOutcome(409, InUse) : new PapiOutcome(204, null));

    private Task<T> Respond<T>(Func<T> value)
    {
        Calls++;
        return Down ? throw new HttpRequestException("PAPI down") : Task.FromResult(value());
    }

    public static PapiInvestigation Sample(PapiModelAssessment? model = null, string? modelError = null) => new(
        Guid.NewGuid(), InvestigationChannel.Sms, "Invest 5k, earn 50k: bit.ly/x", InvestigationStatus.Completed, RiskLevel.High,
        new PapiAnalysis("1.0", RiskLevel.High,
            [new PapiIndicator("Url", "bit.ly/x", "http://bit.ly/x")],
            [new PapiFinding("url.shortener", RiskLevel.Medium, "Shortener.", "bit.ly/x")],
            model, modelError),
        null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
}

public class GetInvestigationViewTests
{
    [Fact]
    public void Flattens_analysis_and_humanizes_model_output()
    {
        var model = new PapiModelAssessment("ollama", "qwen3:4b", "investment_fraud", RiskLevel.High, ["too_good_to_be_true", "urgency"], "Promises 10x returns.");

        var view = Features.Investigations.GetInvestigation.Handler.ToView(FakeProcessApi.Sample(model));

        Assert.Equal("http://bit.ly/x", Assert.Single(view.Indicators).Normalized);
        Assert.Equal("url.shortener", Assert.Single(view.RuleFindings).Code);
        Assert.Equal("Investment fraud", view.AiAssessment!.Category);
        Assert.Equal(["too good to be true", "urgency"], view.AiAssessment.Tactics);
        Assert.Equal("ollama · qwen3:4b", view.AiAssessment.ModelName);
        Assert.Null(view.AiUnavailableReason);
    }

    [Fact]
    public void Model_outage_surfaces_as_ai_unavailable_reason()
    {
        var view = Features.Investigations.GetInvestigation.Handler.ToView(FakeProcessApi.Sample(modelError: "Model down."));

        Assert.Null(view.AiAssessment);
        Assert.Equal("Model down.", view.AiUnavailableReason);
    }

    [Fact]
    public void Pending_investigation_has_empty_lists()
    {
        var pending = FakeProcessApi.Sample() with { Analysis = null, Status = InvestigationStatus.Pending, RiskLevel = null };
        var view = Features.Investigations.GetInvestigation.Handler.ToView(pending);

        Assert.Empty(view.Indicators);
        Assert.Empty(view.RuleFindings);
        Assert.Null(view.AiAssessment);
    }
}

public class ValidatorTests
{
    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Create_rejects_empty_content(string? content) =>
        Assert.False(new Features.Investigations.CreateInvestigation.Validator()
            .Validate(new Features.Investigations.CreateInvestigation.Command(InvestigationChannel.Sms, content!)).IsValid);

    [Fact]
    public void Create_rejects_unknown_channel() =>
        Assert.False(new Features.Investigations.CreateInvestigation.Validator()
            .Validate(new Features.Investigations.CreateInvestigation.Command((InvestigationChannel)42, "x")).IsValid);

    [Fact]
    public void Search_bounds_limit()
    {
        var v = new Features.Investigations.SearchInvestigations.Validator();
        Assert.False(v.Validate(new Features.Investigations.SearchInvestigations.Query(null, null, 0)).IsValid);
        Assert.False(v.Validate(new Features.Investigations.SearchInvestigations.Query(null, null, 101)).IsValid);
        Assert.True(v.Validate(new Features.Investigations.SearchInvestigations.Query("gcash", InvestigationChannel.Sms, 20)).IsValid);
    }
}
