using Pot.Data.Entities;
using Pot.Shared.DependencyInjection;

namespace Pot.App.Concerns.Auth;

public interface IUserPasswordHasher : IPotScopedDependency
{
    /// <summary>
    /// Hashes a password for storage.
    /// </summary>
    /// <param name="user">The user the password belongs to, or <see langword="null"/> during signup.</param>
    /// <param name="password">The password to hash.</param>
    /// <returns>The stored hash.</returns>
    string GetHash(UserEntity? user, string password);

    /// <summary>
    /// Verifies a submitted password against a stored hash, treating a missing hash as no match.
    /// </summary>
    /// <param name="user">The user the password belongs to.</param>
    /// <param name="password">The submitted password.</param>
    /// <param name="passwordHash">The stored hash, or <see langword="null"/> when the user has no password yet.</param>
    /// <returns><see langword="true"/> when the submitted password matches the stored hash.</returns>
    bool IsValidPasswordHash(UserEntity user, string password, string? passwordHash);
}
