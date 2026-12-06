namespace Patrol.Core.Clients;

/// <summary>Access to the clients table. Implemented in Patrol.Data with stored procedures.</summary>
public interface IClientRepository
{
    Task<IReadOnlyList<ClientListItem>> GetAllAsync(ClientFilter filter);

    Task<ClientDetails?> GetByIdAsync(int id);

    Task<int> CreateAsync(ClientData client);

    Task UpdateAsync(int id, ClientData client);
}
