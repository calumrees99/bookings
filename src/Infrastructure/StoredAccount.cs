using System.ComponentModel.DataAnnotations;
using Domain;

namespace Infrastructure;

/// <summary>
/// The one account that can sign in. Its <see cref="Id"/> is always <see cref="OnlyId"/>, so the database itself refuses a second.
/// No column holds a value that can be read back without the app's keys.
/// </summary>
public sealed class StoredAccount
{
    public const int OnlyId = 1;

    public int Id { get; init; } = OnlyId;

    [MaxLength(EmailAddress.MostCharacters)]
    public required string Email { get; init; }

    /// <summary>A salted hash from ASP.NET Core's password hasher.</summary>
    [MaxLength(200)]
    public required string PasswordHash { get; init; }

    /// <summary>The authenticator key, encrypted with the app's data protection keys, because codes are checked against it.</summary>
    [MaxLength(1000)]
    public required string ProtectedAuthenticatorKey { get; init; }

    /// <summary>In UTC.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    public List<StoredRecoveryCode> RecoveryCodes { get; init; } = [];
}
