using Patrol.Core.Clients;

namespace Patrol.Data.Clients;

/// <summary>Clients table through stored procedures (scripts 0020 to 0024).</summary>
public sealed class ClientRepository(StoredProcedureExecutor executor) : IClientRepository
{
    public Task<IReadOnlyList<ClientListItem>> GetAllAsync(ClientFilter filter) =>
        executor.QueryAsync<ClientListItem>(
            "dbo.spGetClients",
            new { filter.SupervisorId, filter.ZoneId, filter.IncludeInactive, Search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim() });

    public Task<ClientDetails?> GetByIdAsync(int id) =>
        executor.QuerySingleOrDefaultAsync<ClientDetails>("dbo.spGetClientById", new { Id = id });

    public Task<int?> GetIdByCodeAsync(string code) =>
        executor.QuerySingleOrDefaultAsync<int?>("dbo.spGetClientIdByCode", new { Code = code });

    public async Task<int> CreateAsync(ClientData client) =>
        await executor.QuerySingleOrDefaultAsync<int>("dbo.spCreateClient", Parameters(client));

    public Task UpdateAsync(int id, ClientData client)
    {
        var parameters = new Dapper.DynamicParameters(Parameters(client));
        parameters.Add("Id", id);
        return executor.ExecuteAsync("dbo.spUpdateClient", parameters);
    }

    private static object Parameters(ClientData client) => new
    {
        client.Code,
        client.ZoneId,
        client.PropertyTypeId,
        client.Name,
        client.Address,
        client.ContactName,
        client.Phone,
        client.Latitude,
        client.Longitude,
        client.RiskLevel,
        client.ContractedRoundsPerWeek,
        client.IsActive,
    };
}
