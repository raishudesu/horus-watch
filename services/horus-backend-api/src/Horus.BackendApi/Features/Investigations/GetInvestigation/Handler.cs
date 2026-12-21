using Horus.BackendApi.ProcessApi;
using MediatR;

namespace Horus.BackendApi.Features.Investigations.GetInvestigation;

public sealed class Handler(IProcessApiClient processApi) : IRequestHandler<Query, Response?>
{
    public async Task<Response?> Handle(Query query, CancellationToken cancellationToken) =>
        await processApi.GetInvestigationAsync(query.Id, cancellationToken) is { } investigation ? ToView(investigation) : null;

    public static Response ToView(PapiInvestigation i)
    {
        var analysis = i.Analysis;
        var model = analysis?.Model;
        return new Response(
            i.Id,
            i.Channel,
            i.Content,
            i.Status,
            i.RiskLevel,
            analysis?.Indicators.Select(x => new IndicatorView(x.Type, x.Value, x.Normalized)).ToList() ?? [],
            analysis?.Findings.Select(f => new RuleFindingView(f.Code, f.Severity, f.Description, f.Evidence)).ToList() ?? [],
            model is null
                ? null
                : new AiAssessmentView(Sentence(model.Category), model.RiskLevel, model.Tactics.Select(Words).ToList(), model.Summary, $"{model.Provider} · {model.Model}"),
            analysis?.ModelError,
            i.FailureReason,
            i.CreatedAt,
            i.CompletedAt);
    }

    private static string Words(string code) => code.Replace('_', ' ');

    private static string Sentence(string code) => Words(code) is [var first, .. var rest] ? char.ToUpperInvariant(first) + rest : code;
}
