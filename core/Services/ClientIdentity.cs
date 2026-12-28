using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace CertSecurity.Core;

public static class ClientIdentity
{
    public static bool IsFingerprint(string? value) =>
        value is { Length: 64 } && value.All(char.IsAsciiHexDigit);

    public static string Fingerprint(X509Certificate2 certificate) =>
        certificate.GetCertHashString(HashAlgorithmName.SHA256);

    // Additional restrictions, never a substitute for platform TLS validation.
    public static bool CanAuthenticate(X509Certificate2 certificate, DateTimeOffset now) =>
        now >= certificate.NotBefore.ToUniversalTime() && now < certificate.NotAfter.ToUniversalTime()
        && !certificate.Extensions.OfType<X509BasicConstraintsExtension>().Any(e => e.CertificateAuthority)
        && certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>()
            .Any(e => e.EnhancedKeyUsages.Cast<Oid>().Any(o => o.Value == "1.3.6.1.5.5.7.3.2"))
        && certificate.Extensions.OfType<X509KeyUsageExtension>()
            .Any(e => e.KeyUsages.HasFlag(X509KeyUsageFlags.DigitalSignature));
}
