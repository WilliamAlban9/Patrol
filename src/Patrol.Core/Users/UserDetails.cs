namespace Patrol.Core.Users;

/// <summary>User as shown in the user management pages (without the password hash).</summary>
public sealed record UserDetails(
    int Id,
    string UserName,
    string FullName,
    string? IdentityNumber,
    string? Phone,
    string? Email,
    string Role,
    bool IsActive,
    DateTime? LockoutEndUtc);

/// <summary>Data entered by the administrator to create a user.</summary>
public sealed record NewUser(
    string UserName,
    string FullName,
    string? IdentityNumber,
    string? Phone,
    string? Email,
    string Role,
    string Password);

/// <summary>Editable data of a user. The user name and the role are fixed once the user exists.</summary>
public sealed record UserChanges(string FullName, string? IdentityNumber, string? Phone, string? Email, bool IsActive);
