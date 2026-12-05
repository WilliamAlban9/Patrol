namespace Patrol.Core.Users;

/// <summary>Access to the users table. Implemented in Patrol.Data with stored procedures.</summary>
public interface IUserRepository
{
    Task<UserAccount?> GetByUserNameAsync(string userName);

    Task<int> CountAsync();

    Task<int> CreateAsync(string userName, string fullName, string role, string passwordHash);

    /// <summary>Stores the result of a sign-in attempt: consecutive failures and end of the lockout, if any.</summary>
    Task SaveLoginStateAsync(int userId, int failedLoginCount, DateTime? lockoutEndUtc);

    Task<IReadOnlyList<UserDetails>> ListAsync();

    Task<UserDetails?> GetByIdAsync(int id);

    Task<int> CreateAsync(NewUser user, string passwordHash);

    Task UpdateAsync(int id, UserChanges changes);

    /// <summary>Replaces the password and clears the failed attempts and the lockout.</summary>
    Task SetPasswordAsync(int id, string passwordHash);
}
