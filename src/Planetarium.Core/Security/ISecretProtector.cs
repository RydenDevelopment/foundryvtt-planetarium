namespace Planetarium.Core.Security;

/// <summary>
/// Encrypts secret values before they are stored in <c>secrets.value_encrypted</c>, and decrypts them
/// when Planetarium needs them (e.g. to pass a licence key to a new Foundry server).
/// </summary>
public interface ISecretProtector
{
    string Protect(string plainText);

    /// <summary>
    /// False if the value can't be decrypted: it was encrypted with a key ring that is gone (the data
    /// volume was lost) or it was never encrypted by Planetarium (e.g. the demo placeholders).
    /// </summary>
    bool TryUnprotect(string cipherText, out string plainText);
}
