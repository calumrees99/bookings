using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace Web;

/// <summary>A record's ID in a cookie, signed so that only this website can make one.</summary>
public static class SignedId
{
    public static string Protect(IDataProtector protector, Guid id)
    {
        ArgumentNullException.ThrowIfNull(protector);
        return protector.Protect(id.ToString("N"));
    }

    /// <summary>Null when there is no cookie, or this website did not make it.</summary>
    public static Guid? Unprotect(IDataProtector protector, string? cookie)
    {
        ArgumentNullException.ThrowIfNull(protector);
        if (cookie is null)
        {
            return null;
        }

        try
        {
            return Guid.TryParseExact(protector.Unprotect(cookie), "N", out Guid id) ? id : null;
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
