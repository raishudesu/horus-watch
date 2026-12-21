using Horus.ProcessApi.Persistence;
using MediatR;

namespace Horus.ProcessApi.Features.Investigations.CreateInvestigation;

/// <summary>
/// Persists the submission as Pending and returns at once, so evidence is never lost and the caller
/// never waits on the model. <see cref="AnalysisWorker"/> picks it up and completes it.
/// </summary>
public sealed class Handler(HorusDbContext db, TimeProvider clock) : IRequestHandler<Command, Response>
{
    public async Task<Response> Handle(Command command, CancellationToken cancellationToken)
    {
        var investigation = Investigation.Start(command.Channel, command.Content, clock.GetUtcNow());
        db.Investigations.Add(investigation);
        await db.SaveChangesAsync(cancellationToken);
        return new Response(investigation.Id, investigation.Status, investigation.RiskLevel);
    }
}
