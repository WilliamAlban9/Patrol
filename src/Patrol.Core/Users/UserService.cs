namespace Patrol.Core.Users;

/// <summary>
/// User management by the administrator (RF-02 and RF-03): create administrators and supervisors, edit their
/// data, reset a password and unlock an account.
/// </summary>
public sealed class UserService(IUserRepository users, IPasswordHasher hasher)
{
    public static readonly Error UserNameTaken = new("users.name_taken", "Ya existe un usuario con ese nombre de usuario.");
    public static readonly Error InvalidRole = new("users.invalid_role", "El rol debe ser administrador o supervisor.");
    public static readonly Error ShortPassword = new(
        "users.short_password", $"La contraseña debe tener al menos {SignInService.MinimumPasswordLength} caracteres.");
    public static readonly Error NotFound = new("users.not_found", "El usuario no existe.");
    public static readonly Error CannotDeactivateSelf = new(
        "users.self_deactivation", "No puede desactivar su propio usuario: el sistema podría quedarse sin administrador.");

    public Task<IReadOnlyList<UserDetails>> ListAsync() => users.ListAsync();

    public Task<UserDetails?> GetAsync(int id) => users.GetByIdAsync(id);

    public async Task<Result<int>> CreateAsync(NewUser user)
    {
        if (user.Role is not (Roles.Admin or Roles.Supervisor))
        {
            return Result<int>.Failure(InvalidRole);
        }

        if (user.Password.Length < SignInService.MinimumPasswordLength)
        {
            return Result<int>.Failure(ShortPassword);
        }

        var userName = user.UserName.Trim();
        if (await users.GetByUserNameAsync(userName) is not null)
        {
            return Result<int>.Failure(UserNameTaken);
        }

        var clean = user with
        {
            UserName = userName,
            FullName = user.FullName.Trim(),
            IdentityNumber = Clean(user.IdentityNumber),
            Phone = Clean(user.Phone),
            Email = Clean(user.Email),
        };
        var id = await users.CreateAsync(clean, hasher.Hash(user.Password));
        return Result<int>.Success(id);
    }

    public async Task<Result> UpdateAsync(int id, UserChanges changes, int currentUserId)
    {
        if (await users.GetByIdAsync(id) is null)
        {
            return Result.Failure(NotFound);
        }

        if (id == currentUserId && !changes.IsActive)
        {
            return Result.Failure(CannotDeactivateSelf);
        }

        await users.UpdateAsync(id, changes with
        {
            FullName = changes.FullName.Trim(),
            IdentityNumber = Clean(changes.IdentityNumber),
            Phone = Clean(changes.Phone),
            Email = Clean(changes.Email),
        });
        return Result.Success();
    }

    /// <summary>Sets a new password chosen by the administrator; it also removes a lockout.</summary>
    public async Task<Result> ResetPasswordAsync(int id, string newPassword)
    {
        if (newPassword.Length < SignInService.MinimumPasswordLength)
        {
            return Result.Failure(ShortPassword);
        }

        if (await users.GetByIdAsync(id) is null)
        {
            return Result.Failure(NotFound);
        }

        await users.SetPasswordAsync(id, hasher.Hash(newPassword));
        return Result.Success();
    }

    /// <summary>
    /// Removes the lockout without changing the password, for a supervisor who knows it and only mistyped it.
    /// </summary>
    public async Task<Result> UnlockAsync(int id)
    {
        if (await users.GetByIdAsync(id) is null)
        {
            return Result.Failure(NotFound);
        }

        await users.SaveLoginStateAsync(id, 0, null);
        return Result.Success();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
