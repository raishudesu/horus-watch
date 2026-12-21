using System.Text.Json;
using System.Text.Json.Serialization;
using Horus.ProcessApi.Features.Investigations.CreateInvestigation;
using Horus.ProcessApi.Inference;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit.Abstractions;

namespace Horus.ProcessApi.Tests;

/// <summary>Runs only when HORUS_EVAL_AI_URL points at an Ollama with the model pulled.</summary>
public sealed class EvalFactAttribute : FactAttribute
{
    public EvalFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("HORUS_EVAL_AI_URL")))
            Skip = "Set HORUS_EVAL_AI_URL (e.g. http://localhost:11434) to run the model evaluation.";
    }
}

/// <summary>
/// The labelled message set in Evals/cases.json, run through the real pipeline (rules + model).
/// Re-run after every prompt, rule or model change; see docs/analysis.md.
/// </summary>
public class EvalTests(ITestOutputHelper output)
{
    [Fact]
    public void Case_file_is_well_formed()
    {
        var cases = LoadCases();
        Assert.NotEmpty(cases);
        Assert.Equal(cases.Count, cases.Select(c => c.Id).Distinct().Count());
        Assert.All(cases, c =>
        {
            Assert.False(string.IsNullOrWhiteSpace(c.Content), c.Id);
            Assert.True(c.Label switch { "legit" => c.MaxRisk is not null, "scam" => c.MinRisk is not null, _ => false },
                $"{c.Id}: legit cases need maxRisk, scam cases need minRisk.");
        });
    }

    [EvalFact]
    public async Task Model_meets_expected_risk_bounds()
    {
        var model = Environment.GetEnvironmentVariable("HORUS_EVAL_MODEL") is { Length: > 0 } m ? m : "qwen3:4b";
        var options = new AiOptions { Model = model.Split(':')[0], ModelVersion = model.Split(':').ElementAtOrDefault(1) ?? "latest" };
        using var http = new HttpClient { BaseAddress = new Uri(Environment.GetEnvironmentVariable("HORUS_EVAL_AI_URL")!), Timeout = TimeSpan.FromMinutes(3) };
        var provider = new OllamaInferenceProvider(http, Options.Create(options), TimeProvider.System);

        var failures = new List<string>();
        output.WriteLine($"Model {model}");
        output.WriteLine($"{"Result",-7} {"Case",-32} {"Overall",-13} {"Model",-26} Rules");
        foreach (var c in LoadCases())
        {
            var analysis = await Analyzer.AnalyzeAsync(provider, NullLogger.Instance, c.Channel, c.Content, CancellationToken.None);
            var inBounds = analysis.Model is not null
                           && (c.MinRisk is null || analysis.RiskLevel >= c.MinRisk)
                           && (c.MaxRisk is null || analysis.RiskLevel <= c.MaxRisk);
            var result = inBounds ? "ok" : c.KnownIssue is not null ? "KNOWN" : "FAIL";
            var modelPart = analysis.Model is { } a ? $"{a.Category}/{a.RiskLevel}" : "unavailable";
            output.WriteLine($"{result,-7} {c.Id,-32} {analysis.RiskLevel,-13} {modelPart,-26} {string.Join(",", analysis.Findings.Select(f => f.Code))}");

            if (result == "FAIL")
                failures.Add($"{c.Id}: overall {analysis.RiskLevel}, expected {(c.MinRisk is { } min ? $">= {min}" : $"<= {c.MaxRisk}")}; model {modelPart}: {analysis.Model?.Summary}");
        }

        Assert.True(failures.Count == 0, "Cases outside their risk bounds:\n" + string.Join("\n", failures));
    }

    private static List<EvalCase> LoadCases()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Evals", "cases.json");
        var json = JsonSerializer.Deserialize<EvalFile>(File.ReadAllText(path), JsonOptions)!;
        return json.Cases;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private sealed record EvalFile(List<EvalCase> Cases);

    private sealed record EvalCase(string Id, string Label, Channel Channel, string Content, RiskLevel? MinRisk, RiskLevel? MaxRisk, string? KnownIssue);
}
