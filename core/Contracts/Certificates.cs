namespace CertSecurity.Core.Contracts;

public enum Validity { Valid, Expiring, Expired }

public record Certificate(string Holder, string Type, DateOnly Expires)
{
    public static IReadOnlyList<string> Types { get; } =
        Array.AsReadOnly(new[] { "e-CNPJ A1", "e-CPF A1", "Cliente TLS", "S/MIME" });

    public string Issuer { get; init; } = "Não informado";
    public string Serial { get; init; } = "Não informado";
    public DateOnly? Issued { get; init; }

    public Validity StatusOn(DateOnly today) => (Expires.DayNumber - today.DayNumber) switch
    {
        < 0 => Validity.Expired,
        <= 30 => Validity.Expiring,
        _ => Validity.Valid
    };
}

// The server must resolve the owner from the authenticated session.
public interface ICertificateCatalog
{
    Task<IReadOnlyList<Certificate>> ListMineAsync(CancellationToken cancellation);
}
