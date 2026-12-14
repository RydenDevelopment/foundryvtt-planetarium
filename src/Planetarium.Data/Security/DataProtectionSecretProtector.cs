using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Planetarium.Core.Security;

namespace Planetarium.Data.Security;

/// <summary>
/// Encrypts secret values with ASP.NET Core Data Protection (AES-256-CBC + HMACSHA256 by default).
/// The key ring lives in Planetarium's data volume (see Program.cs): without it, stored values can't be
/// read, so a database backup is only useful together with that volume.
/// </summary>
public sealed class DataProtectionSecretProtector(IDataProtectionProvider provider) : ISecretProtector
{
    // A fixed purpose string: values encrypted for secrets can't be decrypted for anything else, and the
    // antiforgery tokens that share the key ring can't be decrypted as secrets.
    private readonly IDataProtector protector = provider.CreateProtector("Planetarium.Secrets.v1");

    public string Protect(string plainText) => protector.Protect(plainText);

    public bool TryUnprotect(string cipherText, out string plainText)
    {
        try
        {
            plainText = protector.Unprotect(cipherText);
            return true;
        }
        catch (CryptographicException)
        {
            plainText = "";
            return false;
        }
    }
}
