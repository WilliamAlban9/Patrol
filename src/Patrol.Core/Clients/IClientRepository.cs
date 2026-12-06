namespace Patrol.Core.Clients;

/// <summary>Access to the clients table. Implemented in Patrol.Data with stored procedures.</summary>
public interface IClientRepository
{
    Task<IReadOnlyList<ClientListItem>> GetAllAsync(ClientFilter filter);

    Task<ClientDetails?> GetByIdAsync(int id);

    /// <summary>Identifier of the client with that code, active or not; null if none.</summary>
    Task<int?> GetIdByCodeAsync(string code);

    Task<int> CreateAsync(ClientData client);

    Task UpdateAsync(int id, ClientData client);
}
