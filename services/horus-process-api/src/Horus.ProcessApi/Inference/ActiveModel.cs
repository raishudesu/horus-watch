using Dapper;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Horus.ProcessApi.Inference;

/// <summary>The model analyses run on: the operator's pick, else the configured default.</summary>
public interface IActiveModel
{
    Task<string> GetAsync(CancellationToken cancellationToken);
}

public sealed class StoredActiveModel(NpgsqlDataSource dataSource, IOptions<AiOptions> ai) : IActiveModel
{
    public const string SettingKey = "ai.model";

    public async Task<string> GetAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
                   "select value from app_settings where key = @Key", new { Key = SettingKey }, cancellationToken: cancellationToken))
               ?? ai.Value.ModelTag;
    }
}
