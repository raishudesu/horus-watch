using Dapper;
using MediatR;
using Npgsql;

namespace Horus.ProcessApi.Features.Investigations.SearchInvestigations;

public sealed class Handler(NpgsqlDataSource dataSource) : IRequestHandler<Query, Response>
{
    // shortcut: ILIKE scans the table; add pg_trgm or full-text search once volume makes it slow.
    private const string Sql = """
        select id, channel, status, risk_level, left(content, 160) as preview, created_at
        from investigations
        where (@Pattern is null or content ilike @Pattern)
          and (@Channel is null or channel = @Channel)
        order by created_at desc
        limit @Limit
        """;

    public async Task<Response> Handle(Query query, CancellationToken cancellationToken)
    {
        var pattern = string.IsNullOrWhiteSpace(query.Term)
            ? null
            : "%" + query.Term.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<Row>(new CommandDefinition(
            Sql, new { Pattern = pattern, Channel = query.Channel?.ToString(), query.Limit }, cancellationToken: cancellationToken));

        return new Response(rows.Select(r => new Item(
            r.Id,
            Enum.Parse<Channel>(r.Channel),
            Enum.Parse<InvestigationStatus>(r.Status),
            r.RiskLevel is null ? null : Enum.Parse<RiskLevel>(r.RiskLevel),
            r.Preview,
            new DateTimeOffset(r.CreatedAt, TimeSpan.Zero))).ToList());
    }

    private sealed class Row
    {
        public Guid Id { get; init; }
        public string Channel { get; init; } = "";
        public string Status { get; init; } = "";
        public string? RiskLevel { get; init; }
        public string Preview { get; init; } = "";
        public DateTime CreatedAt { get; init; }
    }
}
