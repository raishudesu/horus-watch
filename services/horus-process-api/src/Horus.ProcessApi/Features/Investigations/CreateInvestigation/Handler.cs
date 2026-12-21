using Horus.ProcessApi.Inference;
using Horus.ProcessApi.Persistence;
using MediatR;
using System.Text.Json;

namespace Horus.ProcessApi.Features.Investigations.CreateInvestigation;

/// <summary>
/// Persists the submission first so evidence is never lost, then analyses it synchronously.
/// The Pending status leaves room to move analysis to a background job without a schema change.
/// </summary>
public sealed class Handler(HorusDbContext db, IInferenceProvider inference, TimeProvider clock, ILogger<Handler> logger)
    : IRequestHandler<Command, Response>
{
    public async Task<Response> Handle(Command command, CancellationToken cancellationToken)
    {
        var investigation = Investigation.Start(command.Channel, command.Content, clock.GetUtcNow());
        db.Investigations.Add(investigation);
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            var analysis = await Analyzer.AnalyzeAsync(inference, logger, command.Channel, command.Content, cancellationToken);
            investigation.Complete(analysis.RiskLevel, JsonSerializer.Serialize(analysis, Analysis.Json), clock.GetUtcNow());
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Analysis failed for investigation {InvestigationId}", investigation.Id);
            investigation.Fail("Analysis failed unexpectedly.", clock.GetUtcNow());
        }

        await db.SaveChangesAsync(cancellationToken);
        return new Response(investigation.Id, investigation.Status, investigation.RiskLevel);
    }
}
