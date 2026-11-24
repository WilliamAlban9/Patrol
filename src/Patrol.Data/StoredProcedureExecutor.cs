using System.Data;
using Dapper;

namespace Patrol.Data;

/// <summary>
/// Single entry point for calling stored procedures with Dapper. Repositories use it instead of
/// writing SQL, so every database operation lives in a versioned script.
/// </summary>
public sealed class StoredProcedureExecutor(SqlConnectionFactory connectionFactory)
{
    public async Task<IReadOnlyList<T>> QueryAsync<T>(string procedure, object? parameters = null)
    {
        using var connection = connectionFactory.Create();
        var rows = await connection.QueryAsync<T>(procedure, parameters, commandType: CommandType.StoredProcedure);
        return rows.AsList();
    }

    public async Task<T?> QuerySingleOrDefaultAsync<T>(string procedure, object? parameters = null)
    {
        using var connection = connectionFactory.Create();
        return await connection.QuerySingleOrDefaultAsync<T>(procedure, parameters, commandType: CommandType.StoredProcedure);
    }

    public async Task<int> ExecuteAsync(string procedure, object? parameters = null)
    {
        using var connection = connectionFactory.Create();
        return await connection.ExecuteAsync(procedure, parameters, commandType: CommandType.StoredProcedure);
    }
}
