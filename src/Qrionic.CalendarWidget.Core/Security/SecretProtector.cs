using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace Qrionic.CalendarWidget.Core.Security;

/// <summary>Encrypts small secrets (URLs, tokens) and data at rest.</summary>
public interface ISecretProtector
{
    string Protect(string plainText);

    /// <exception cref="SecretUnavailableException">The value cannot be decrypted (other user/machine, tampered).</exception>
    string Unprotect(string protectedText);

    byte[] ProtectBytes(byte[] data);

    /// <exception cref="SecretUnavailableException">The value cannot be decrypted.</exception>
    byte[] UnprotectBytes(byte[] data);
}

/// <summary>A protected value could not be decrypted.</summary>
public sealed class SecretUnavailableException : Exception
{
    public SecretUnavailableException() { }

    public SecretUnavailableException(string message) : base(message) { }

    public SecretUnavailableException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>
/// Windows DPAPI (CurrentUser scope). Secrets can only be decrypted by the same Windows user
/// on the same machine (or with a roaming profile). Copying the settings file to another
/// machine therefore requires re-entering the calendar link – by design.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DpapiSecretProtector : ISecretProtector
{
    private const string Prefix = "dpapi1:";

    // Not a secret: only separates our blobs from other apps' DPAPI blobs of the same user.
    private static readonly byte[] Entropy = "qrionic-labs/ql-calendar-widget/v1"u8.ToArray();

    public string Protect(string plainText)
    {
        ArgumentNullException.ThrowIfNull(plainText);
        var bytes = ProtectBytes(Encoding.UTF8.GetBytes(plainText));
        return Prefix + Convert.ToBase64String(bytes);
    }

    public string Unprotect(string protectedText)
    {
        if (string.IsNullOrEmpty(protectedText) || !protectedText.StartsWith(Prefix, StringComparison.Ordinal))
        {
            throw new SecretUnavailableException("Unknown secret format.");
        }

        byte[] blob;
        try
        {
            blob = Convert.FromBase64String(protectedText[Prefix.Length..]);
        }
        catch (FormatException ex)
        {
            throw new SecretUnavailableException("Secret is not valid base64.", ex);
        }

        return Encoding.UTF8.GetString(UnprotectBytes(blob));
    }

    public byte[] ProtectBytes(byte[] data) =>
        ProtectedData.Protect(data, Entropy, DataProtectionScope.CurrentUser);

    public byte[] UnprotectBytes(byte[] data)
    {
        try
        {
            return ProtectedData.Unprotect(data, Entropy, DataProtectionScope.CurrentUser);
        }
        catch (CryptographicException ex)
        {
            throw new SecretUnavailableException("Secret cannot be decrypted for this user.", ex);
        }
    }
}
