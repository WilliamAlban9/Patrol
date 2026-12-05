using Patrol.Core.Users;

namespace Patrol.Web.Infrastructure;

/// <summary>Passwords stored with BCrypt (salted, deliberately slow hash), work factor 12.</summary>
public sealed class BCryptPasswordHasher : IPasswordHasher
{
    private const int WorkFactor = 12;

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);

    public bool Verify(string password, string hash) => BCrypt.Net.BCrypt.Verify(password, hash);
}
