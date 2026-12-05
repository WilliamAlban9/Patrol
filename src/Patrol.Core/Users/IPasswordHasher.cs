namespace Patrol.Core.Users;

/// <summary>One-way password hashing. The web application implements it with BCrypt.</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string hash);
}
