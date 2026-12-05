namespace Patrol.Core.Users;

/// <summary>
/// Signs users in (RF-01) and applies the lockout rule: after 5 consecutive failed attempts the account is locked
/// for 15 minutes. Every failure returns the same message, so it never reveals whether the user name exists,
/// the password was wrong, the account is inactive or the account is locked.
/// </summary>
public sealed class SignInService(IUserRepository users, IPasswordHasher hasher, TimeProvider clock)
{
    public const int MaxFailedAttempts = 5;

    public const int MinimumPasswordLength = 8;

    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public static readonly Error InvalidCredentials = new(
        "auth.invalid",
        "Usuario o contraseña incorrectos, o cuenta bloqueada temporalmente. Si el problema continúa, contacte al administrador.");

    // Hash compared when the user does not exist, so the answer takes about the same time in every case.
    private readonly Lazy<string> dummyHash = new(() => hasher.Hash(Guid.NewGuid().ToString()));

    public async Task<Result<SignedInUser>> SignInAsync(string userName, string password)
    {
        var user = await users.GetByUserNameAsync(userName.Trim());
        if (user is null)
        {
            hasher.Verify(password, dummyHash.Value);
            return Result<SignedInUser>.Failure(InvalidCredentials);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        if (!user.IsActive || user.LockoutEndUtc > now)
        {
            return Result<SignedInUser>.Failure(InvalidCredentials);
        }

        if (!hasher.Verify(password, user.PasswordHash))
        {
            // The counter starts again after a lockout, so the user gets five new attempts when it ends.
            var failures = user.FailedLoginCount + 1;
            if (failures >= MaxFailedAttempts)
            {
                await users.SaveLoginStateAsync(user.Id, 0, now.Add(LockoutDuration));
            }
            else
            {
                await users.SaveLoginStateAsync(user.Id, failures, null);
            }

            return Result<SignedInUser>.Failure(InvalidCredentials);
        }

        if (user.FailedLoginCount > 0 || user.LockoutEndUtc is not null)
        {
            await users.SaveLoginStateAsync(user.Id, 0, null);
        }

        return Result<SignedInUser>.Success(new SignedInUser(user.Id, user.UserName, user.FullName, user.Role));
    }

    /// <summary>
    /// Creates the first administrator when the users table is empty (new installation). The credentials come from
    /// configuration outside the repository; nothing is created if users already exist.
    /// </summary>
    public async Task<bool> EnsureInitialAdminAsync(string userName, string fullName, string password)
    {
        if (await users.CountAsync() > 0)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(userName) || password.Length < MinimumPasswordLength)
        {
            throw new ArgumentException(
                $"The initial administrator needs a user name and a password of at least {MinimumPasswordLength} characters.");
        }

        await users.CreateAsync(userName.Trim(), fullName.Trim(), Roles.Admin, hasher.Hash(password));
        return true;
    }
}
