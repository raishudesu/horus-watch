using System.Text.Json;
using Horus.BuildingBlocks.Messaging;
using Horus.ProcessApi.Inference;
using Horus.ProcessApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Horus.ProcessApi.Features.Investigations.CreateInvestigation;

/// <summary>
/// Analyses Pending investigations one at a time, oldest first. The row stays locked
/// (FOR UPDATE SKIP LOCKED) for the whole analysis, so several PAPI instances never take the same
/// row, and a crash rolls the row back to Pending to be retried instead of leaving it stuck.
/// </summary>
public sealed class AnalysisWorker(IServiceScopeFactory scopes, IEventPublisher events, TimeProvider clock, ILogger<AnalysisWorker> logger) : BackgroundService
{
    // shortcut: polls the table; switch to LISTEN/NOTIFY or a queue if idle polling ever shows up in DB load.
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var worked = false;
            try
            {
                worked = await AnalyseNextAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // Database down or similar: log, back off, keep the worker alive.
                logger.LogError(ex, "Analysis worker iteration failed");
            }

            if (!worked)
                await Task.Delay(IdleDelay, clock, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
        }
    }

    /// <returns>True when an investigation was processed, so the next one is fetched without waiting.</returns>
    private async Task<bool> AnalyseNextAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HorusDbContext>();
        var inference = scope.ServiceProvider.GetRequiredService<IInferenceProvider>();

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var pending = await db.Investigations
                .FromSql($"SELECT * FROM investigations WHERE status = 'Pending' ORDER BY created_at LIMIT 1 FOR UPDATE SKIP LOCKED")
                .ToListAsync(ct);
            if (pending is not [var investigation])
                return false;

            try
            {
                var analysis = await Analyzer.AnalyzeAsync(inference, logger, investigation.Channel, investigation.Content, ct);
                investigation.Complete(analysis.RiskLevel, JsonSerializer.Serialize(analysis, Analysis.Json), clock.GetUtcNow());
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Analysis failed for investigation {InvestigationId}", investigation.Id);
                investigation.Fail("Analysis failed unexpectedly.", clock.GetUtcNow());
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await PublishSettledAsync(investigation, ct);
            return true;
        }, cancellationToken);
    }

    // After commit, so a subscriber that re-reads the investigation sees the result. A lost event only delays the UI.
    private async Task PublishSettledAsync(Investigation investigation, CancellationToken cancellationToken)
    {
        try
        {
            await events.PublishAsync(RedisRegistration.InvestigationSettledChannel, new { investigation.Id, investigation.Status });
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Could not publish settled event for investigation {InvestigationId}", investigation.Id);
        }
    }
}
