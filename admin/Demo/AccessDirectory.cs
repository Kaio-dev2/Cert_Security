using System.Net.Mail;

using CertSecurity.Core.Contracts;

namespace CertAdmin.Demo;

public record Person(int Id, string Name, string Email, string Department, bool Active = true, string Computer = "")
{
    public override string ToString() => $"{Name} · {Email}";
}
public record Entry(int Id, Certificate Data)
{
    public override string ToString() => $"{Data.Holder} · {Data.Serial}";
}
public record Grant(int Id, int PersonId, int EntryId, DateOnly Until, string Reason, bool Revoked = false, string Computer = "");
public record Change(DateTimeOffset At, string Actor, string Action, string Target, int? EntryId = null);

// In-memory model for the local demonstration only. No private keys or PFX data.
public sealed partial class AccessDirectory
{
    private readonly List<Person> people = [];
    private readonly List<Entry> certificates = [];
    private readonly List<Grant> grants = [];
    private readonly List<Change> changes = [];
    private int next = 1;
    public IReadOnlyList<Person> People => people.AsReadOnly();
    public IReadOnlyList<Entry> Certificates => certificates.AsReadOnly();
    public IReadOnlyList<Grant> Grants => grants.AsReadOnly();
    public IReadOnlyList<Change> Changes => changes.AsReadOnly();
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    private void Log(string action, string target, int? entryId = null) =>
        changes.Insert(0, new(DateTimeOffset.Now, "Administração demo", action, target, entryId));
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    private static string Field(string value)
    {
        var text = value.Trim();
        Check(text.Length is > 0 and <= 120 && !text.Any(char.IsControl), "Preencha os campos com até 120 caracteres.");
        return text;
    }
    private Person User(int id) => people.Single(p => p.Id == id);
    private Entry Cert(int id) => certificates.Single(c => c.Id == id);
    private string Pair(Grant grant) => $"{User(grant.PersonId).Email} · {grant.Computer} → {Cert(grant.EntryId)}";

    public Person SavePerson(int? id, string name, string email, string department, string? computer = null)
    {
        email = Field(email).ToLowerInvariant();
        Check(MailAddress.TryCreate(email, out var address) && address.Address == email, "Informe um e-mail válido.");
        Check(!people.Any(p => p.Id != id && p.Email == email), "E-mail já cadastrado.");
        var old = id.HasValue ? User(id.Value) : null;
        Check(old == null || old.Email == email || !grants.Any(g => g.PersonId == id),
            "O e-mail identifica uma conta com histórico. Cadastre outra conta.");
        var pc = computer?.Trim().ToUpperInvariant() ?? old?.Computer ?? "";
        Check(pc.Length <= 63 && pc.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'), "Use letras, números e hífen no nome do computador.");
        Check(pc.Length == 0 || !people.Any(p => p.Id != id && p.Computer == pc), "Computador já vinculado a outro usuário.");
        Check(old == null || old.Computer == pc || !grants.Any(g => g.PersonId == id && Status(g, Today) == "Ativa"),
            "Revogue os acessos vigentes antes de trocar o computador.");
        var person = new Person(id ?? next++, Field(name), email, Field(department), old?.Active ?? true, pc);
        if (old == null) people.Add(person);
        else people[people.IndexOf(old)] = person;
        Log(old == null ? "Usuário criado" : "Usuário editado", $"{person} · {person.Department} · {pc}");
        return person;
    }

    public void TogglePerson(int id)
    {
        var person = User(id);
        if (person.Active)
            foreach (var grant in grants.Where(g => g.PersonId == id && !g.Revoked && g.Until >= Today).ToArray())
                Revoke(grant.Id, "Bloqueio de conta");
        if (person.Active)
            foreach (var plan in PlansFor(id)) SetSeat(plan.Id, id, false);
        people[people.IndexOf(person)] = person with { Active = !person.Active };
        Log(person.Active ? "Conta bloqueada" : "Conta reativada", person.ToString());
    }

    public void DeletePerson(int id)
    {
        var person = User(id);
        Check(!grants.Any(g => g.PersonId == id), "Conta com histórico de autorizações. Use Bloquear para preservar os vínculos.");
        people.Remove(person);
        Log("Usuário excluído", person.ToString());
    }

    public Entry SaveCertificate(int? id, Certificate value)
    {
        var serial = Field(value.Serial).Replace(" ", "").ToUpperInvariant();
        Check(serial.Length is >= 2 and <= 64 && serial.All(Uri.IsHexDigit), "Informe uma série hexadecimal de 2 a 64 caracteres.");
        Check(Certificate.Types.Contains(value.Type), "Selecione o tipo.");
        Check(value.Issued <= Today && value.Issued < value.Expires, "A emissão deve ser até hoje e anterior ao vencimento.");
        var data = value with { Holder = Field(value.Holder), Issuer = Field(value.Issuer), Serial = value.Serial.Trim().ToUpperInvariant() };
        Check(!certificates.Any(c => c.Id != id && c.Data.Serial.Replace(" ", "") == serial &&
            c.Data.Issuer.Equals(data.Issuer, StringComparison.OrdinalIgnoreCase)), "Emissor e série já cadastrados.");
        var old = id.HasValue ? Cert(id.Value) : null;
        if (old != null && grants.Any(g => g.EntryId == id))
            Check(old.Data with { Holder = data.Holder } == data, "Com histórico, apenas o nome de exibição pode mudar. Cadastre renovações separadamente.");
        var entry = new Entry(id ?? next++, data);
        if (old == null) certificates.Add(entry);
        else certificates[certificates.IndexOf(old)] = entry;
        Log(old == null ? "Certificado cadastrado" : "Certificado editado", entry.ToString(), entry.Id);
        return entry;
    }

    public void DeleteCertificate(int id)
    {
        var entry = Cert(id);
        Check(!grants.Any(g => g.EntryId == id), "Há histórico de autorizações. Revogue os acessos e preserve o cadastro.");
        certificates.Remove(entry);
        Log("Certificado excluído", entry.ToString(), entry.Id);
    }

    public string Status(Grant grant, DateOnly day)
    {
        if (grant.Revoked) return "Revogada";
        if (!User(grant.PersonId).Active) return "Bloqueada";
        var data = Cert(grant.EntryId).Data;
        if (grant.Until < day || data.Expires < day) return "Expirada";
        return data.Issued <= day ? "Ativa" : "Pendente";
    }

    public IReadOnlyList<Certificate> ForPerson(int personId, DateOnly day) =>
        grants.Where(g => g.PersonId == personId && Status(g, day) == "Ativa")
              .Select(g => Cert(g.EntryId).Data).ToArray();

    public Grant SaveGrant(int? id, int personId, int entryId, DateOnly until, string reason)
    {
        var person = User(personId);
        var certificate = Cert(entryId).Data;
        var previous = id.HasValue ? grants.Single(g => g.Id == id) : null;
        Check(previous == null || (previous.PersonId == personId && previous.EntryId == entryId &&
            Status(previous, Today) == "Ativa"), "Crie uma nova autorização para este vínculo.");
        Check(person.Active, "Conta bloqueada.");
        Check(certificate.Issued <= Today && until >= Today && until <= certificate.Expires,
            $"O fim do acesso deve estar entre hoje e {certificate.Expires:dd/MM/yyyy}.");
        Check(!grants.Any(g => g.Id != id && g.PersonId == personId && g.EntryId == entryId &&
            Status(g, Today) == "Ativa"), "Este usuário já tem acesso. Edite a autorização existente.");
        var grant = new Grant(id ?? next++, personId, entryId, until, Field(reason), Computer: person.Computer);
        if (previous == null) grants.Add(grant);
        else grants[grants.IndexOf(previous)] = grant;
        Log(previous == null ? "Acesso concedido" : "Prazo ou motivo alterado",
            $"{Pair(grant)} · até {until:dd/MM/yyyy} · {grant.Reason}", entryId);
        return grant;
    }

    public int ActiveCount(int entryId) =>
        grants.Count(g => g.EntryId == entryId && Status(g, Today) == "Ativa");

    public void RevokeAll(int entryId, string reason)
    {
        var active = grants.Where(g => g.EntryId == entryId && Status(g, Today) == "Ativa").ToArray();
        Check(active.Length > 0, "Não há acessos ativos a revogar.");
        var note = Field(reason);
        foreach (var grant in active) Revoke(grant.Id, note);
    }

    public void Revoke(int id, string reason)
    {
        var grant = grants.Single(g => g.Id == id);
        Check(!grant.Revoked, "Acesso já revogado.");
        var note = Field(reason);
        grants[grants.IndexOf(grant)] = grant with { Revoked = true };
        Log("Acesso revogado", $"{Pair(grant)} · {note}", grant.EntryId);
    }
}
