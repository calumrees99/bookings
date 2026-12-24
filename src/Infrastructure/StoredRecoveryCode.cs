using System.ComponentModel.DataAnnotations;

namespace Infrastructure;

/// <summary>One of the account's recovery codes, kept only as a salted hash from ASP.NET Core's password hasher.</summary>
public sealed class StoredRecoveryCode
{
    public Guid Id { get; init; }

    public int AccountId { get; init; }

    [MaxLength(200)]
    public required string Hash { get; init; }
}
