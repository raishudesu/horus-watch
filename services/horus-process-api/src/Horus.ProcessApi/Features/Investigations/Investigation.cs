namespace Horus.ProcessApi.Features.Investigations;

/// <summary>Write model (EF Core). Reads go through Dapper in each query slice.</summary>
public sealed class Investigation
{
    public Guid Id { get; private init; }
    public Channel Channel { get; private init; }
    public string Content { get; private init; } = "";
    public InvestigationStatus Status { get; private set; }
    public RiskLevel? RiskLevel { get; private set; }

    /// <summary>Serialized <see cref="Analysis"/> (contract v1) as jsonb.</summary>
    public string? Analysis { get; private set; }

    public string? FailureReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private init; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public static Investigation Start(Channel channel, string content, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        Channel = channel,
        Content = content,
        Status = InvestigationStatus.Pending,
        CreatedAt = now,
    };

    public void Complete(RiskLevel riskLevel, string analysisJson, DateTimeOffset now)
    {
        Status = InvestigationStatus.Completed;
        RiskLevel = riskLevel;
        Analysis = analysisJson;
        CompletedAt = now;
    }

    public void Fail(string reason, DateTimeOffset now)
    {
        Status = InvestigationStatus.Failed;
        FailureReason = reason;
        CompletedAt = now;
    }
}
