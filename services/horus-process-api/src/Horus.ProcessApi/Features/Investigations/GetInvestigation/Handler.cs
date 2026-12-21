using System.Text.Json;
using Dapper;
using MediatR;
using Npgsql;

namespace Horus.ProcessApi.Features.Investigations.GetInvestigation;

public sealed class Handler(NpgsqlDataSource dataSource) : IRequestHandler<Query, Response?>
{
    private const string Sql = """
        select id, channel, content, status, risk_level, analysis::text as analysis, failure_reason, created_at, completed_at
        from investigations
        where id = @Id
        """;

    public async Task<Response?> Handle(Query query, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(Sql, query, cancellationToken: cancellationToken));
        if (row is null) return null;

        return new Response(
            row.Id,
            Enum.Parse<Channel>(row.Channel),
            row.Content,
            Enum.Parse<InvestigationStatus>(row.Status),
            row.RiskLevel is null ? null : Enum.Parse<RiskLevel>(row.RiskLevel),
            row.Analysis is null ? null : JsonSerializer.Deserialize<Analysis>(row.Analysis, Analysis.Json),
            row.FailureReason,
            new DateTimeOffset(row.CreatedAt, TimeSpan.Zero),
            row.CompletedAt is { } done ? new DateTimeOffset(done, TimeSpan.Zero) : null);
    }

    // timestamptz reads back as UTC DateTime; enums are stored as text.
    private sealed class Row
    {
        public Guid Id { get; init; }
        public string Channel { get; init; } = "";
        public string Content { get; init; } = "";
        public string Status { get; init; } = "";
        public string? RiskLevel { get; init; }
        public string? Analysis { get; init; }
        public string? FailureReason { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? CompletedAt { get; init; }
    }
}
