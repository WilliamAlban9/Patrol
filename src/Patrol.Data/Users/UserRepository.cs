using Patrol.Core.Users;

namespace Patrol.Data.Users;

/// <summary>Users table through stored procedures (scripts 0004 to 0011).</summary>
public sealed class UserRepository(StoredProcedureExecutor executor) : IUserRepository
{
    public Task<UserAccount?> GetByUserNameAsync(string userName) =>
        executor.QuerySingleOrDefaultAsync<UserAccount>("dbo.spGetUserByUserName", new { UserName = userName });

    public async Task<int> CountAsync() =>
        await executor.QuerySingleOrDefaultAsync<int>("dbo.spCountUsers");

    public async Task<int> CreateAsync(string userName, string fullName, string role, string passwordHash) =>
        await executor.QuerySingleOrDefaultAsync<int>(
            "dbo.spCreateUser",
            new { UserName = userName, FullName = fullName, Role = role, PasswordHash = passwordHash });

    public Task SaveLoginStateAsync(int userId, int failedLoginCount, DateTime? lockoutEndUtc) =>
        executor.ExecuteAsync(
            "dbo.spSaveUserLoginState",
            new { Id = userId, FailedLoginCount = failedLoginCount, LockoutEndUtc = lockoutEndUtc });

    public Task<IReadOnlyList<UserDetails>> ListAsync() =>
        executor.QueryAsync<UserDetails>("dbo.spGetUsers");

    public Task<UserDetails?> GetByIdAsync(int id) =>
        executor.QuerySingleOrDefaultAsync<UserDetails>("dbo.spGetUserById", new { Id = id });

    public async Task<int> CreateAsync(NewUser user, string passwordHash) =>
        await executor.QuerySingleOrDefaultAsync<int>(
            "dbo.spCreateUser",
            new
            {
                user.UserName,
                user.FullName,
                user.Role,
                PasswordHash = passwordHash,
                user.IdentityNumber,
                user.Phone,
                user.Email,
            });

    public Task UpdateAsync(int id, UserChanges changes) =>
        executor.ExecuteAsync(
            "dbo.spUpdateUser",
            new { Id = id, changes.FullName, changes.IdentityNumber, changes.Phone, changes.Email, changes.IsActive });

    public Task SetPasswordAsync(int id, string passwordHash) =>
        executor.ExecuteAsync("dbo.spSetUserPassword", new { Id = id, PasswordHash = passwordHash });
}
