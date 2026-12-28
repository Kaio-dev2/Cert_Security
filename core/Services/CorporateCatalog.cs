using System.Net;
using System.Text.Json;
using System.Net.Http.Json;
using System.Security.Cryptography.X509Certificates;
using CertSecurity.Core.Contracts;

namespace CertSecurity.Core;

public sealed class CorporateCatalog : ICertificateCatalog
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        PropertyNameCaseInsensitive = false
    };

    internal static async Task<Certificate[]> ReadCatalogAsync(HttpContent content, CancellationToken cancellation)
    {
        var items = await content.ReadFromJsonAsync<Certificate[]>(Options, cancellation).ConfigureAwait(false)
            ?? throw new InvalidDataException();
        foreach (var item in items)
        {
            if (item is null || !ValidText(item.Holder) || !ValidText(item.Issuer) ||
                !ValidText(item.Serial) || !Certificate.Types.Contains(item.Type) ||
                item.Issued is not { } issued || issued >= item.Expires)
                throw new InvalidDataException();
        }
        return items;
    }

    private static bool ValidText(string? value) => !string.IsNullOrWhiteSpace(value)
        && value.Length <= 120 && value != "Não informado" && !value.Any(char.IsControl);

    public static Uri Endpoint(string? origin)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            uri.UserInfo.Length != 0 || uri.AbsolutePath != "/" || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidOperationException("Configure a origem HTTPS do catálogo.");
        return new Uri(uri, "/v1/me/certificates");
    }

    public async Task<IReadOnlyList<Certificate>> ListMineAsync(CancellationToken cancellation)
    {
        var uri = Endpoint(Environment.GetEnvironmentVariable("CERTAGENT_ORIGIN"));
        var pin = Environment.GetEnvironmentVariable("CERTAGENT_CLIENT_SHA256");
        if (!ClientIdentity.IsFingerprint(pin)) throw new InvalidOperationException();

        // Reopen on every refresh so removal and rotation take effect without restarting.
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
        var certificates = store.Certificates;
        try
        {
            var leaf = certificates.Cast<X509Certificate2>().Single(c =>
                ClientIdentity.Fingerprint(c).Equals(pin, StringComparison.OrdinalIgnoreCase)
                && c.HasPrivateKey && ClientIdentity.CanAuthenticate(c, DateTimeOffset.UtcNow));
            using var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                CheckCertificateRevocationList = true,
                ClientCertificateOptions = ClientCertificateOption.Manual
            };
            handler.ClientCertificates.Add(leaf);
            using var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(10),
                MaxResponseContentBufferSize = 2 * 1024 * 1024
            };
            using var response = await client.GetAsync(uri, cancellation).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK) throw new UnauthorizedAccessException();
            return await ReadCatalogAsync(response.Content, cancellation).ConfigureAwait(false);
        }
        finally
        {
            foreach (var certificate in certificates) certificate.Dispose();
        }
    }
}
