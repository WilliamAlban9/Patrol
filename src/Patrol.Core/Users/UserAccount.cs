namespace Patrol.Core.Users;

/// <summary>User as stored in the database, with the fields needed to sign in.</summary>
public sealed record UserAccount(
    int Id,
    string UserName,
    string FullName,
    string Role,
    string PasswordHash,
    bool IsActive,
    int FailedLoginCount,
    DateTime? LockoutEndUtc);

/// <summary>User that has just signed in; what the web application keeps in the authentication cookie.</summary>
public sealed record SignedInUser(int Id, string UserName, string FullName, string Role);
