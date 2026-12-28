using CertAdmin.Demo;
using CertSecurity.Core.Contracts;

namespace CertAdmin;

public sealed record AdminLine(int Id, string Name, string Subtitle, string Detail,
    string Extra, string Status, string Description, bool Active)
{
    public bool HasStatus => Status.Length > 0;
}

public sealed partial class Dashboard
{
    private int? viewer;
    private string adminSearch = "";
    private AdminLine? selectedLine;
    private (int? User, int? Certificate)? relation;
    private AccessDirectory Directory => ((DemoCatalog)catalog).Directory;
    public bool Admin => SignedIn && viewer == null && catalog is DemoCatalog;
    public bool CanManage => Admin && !Busy;
    public int ActiveCount => SelectedEntry is { } entry ? Directory.ActiveCount(entry.Id) : 0;
    public bool CanRevokeAll => CanManage && ActiveCount > 0;
    public string LinkedLabel => $"Autorizações ({ActiveCount})";
    public bool CanCreate => CanManage && (!Grants ||
        ((RelatedUser == null || Directory.People.Any(p => p.Id == RelatedUser && p.Active)) &&
         (RelatedEntry == null || Directory.Certificates.Any(c => c.Id == RelatedEntry && c.Data.Expires >= DateOnly.FromDateTime(DateTime.Today)))));
    public bool CanGrantSelected => CanManage && Selected is { Expired: false };
    public bool InventoryActions => Admin && ShowList;
    public bool Users => Admin && Page == 4;
    public bool Grants => Admin && Page == 5;
    public bool Audit => Admin && Page == 6;
    public bool Management => Users || Grants || Audit || Licenses;
    public bool Editable => Users || Grants || Licenses;
    public bool CanEdit => SelectedLine != null && (Users || Licenses || Grants && SelectedLine.Active);
    public bool HasLine => SelectedLine != null;
    public string NewLabel => Licenses ? "+ Nova licença" : Users ? "+ Novo usuário" : "+ Conceder acesso";
    public string ToggleLabel => SelectedLine?.Active == true ? "Bloquear" : "Reativar";
    public string ConsoleName => !Demo ? "Consulta corporativa" : !SignedIn ? "Ambiente de teste" : Admin ? "Administração" : "Consulta";
    public string SessionName => !Demo ? "Consulta individual" : viewer is int id ? Directory.People.Single(p => p.Id == id).Name : "Administração demo";
    public string Initials => !Demo ? "ID" : viewer == null ? "AD" : SessionName[..1].ToUpperInvariant();
    public string Mode => Admin ? "Alterações locais em memória" : "Somente leitura";
    public string FirstColumn => Licenses ? "Produto" : Users ? "Nome e e-mail" : Grants ? "Usuário" : "Data e responsável";
    public string SecondColumn => Licenses ? "Uso / vagas" : Users ? "Departamento" : Grants ? "Certificado" : "Operação";
    public string ThirdColumn => Licenses ? "Validade" : Users ? "Acessos" : Grants ? "Acesso até" : "Detalhes";
    public string FourthColumn => Licenses ? "Situação" : Users ? "Conta" : Grants ? "Autorização" : "";
    public string SearchHint => Licenses ? "Produto, fornecedor ou situação" : Users ? "Nome, e-mail, setor ou computador" : Grants ? "Usuário, certificado, série ou situação" : "Operação, responsável ou detalhe";
    public string AdminSearch
    {
        get => adminSearch;
        set { if (adminSearch != value) { adminSearch = value ?? ""; SelectResult(); } }
    }
    public AdminLine? SelectedLine
    {
        get => selectedLine;
        set { if (value != null && value != selectedLine) { selectedLine = value; Refresh(); } }
    }
    public string SelectionSummary => SelectedLine?.Description ?? "Selecione uma linha para ver os detalhes.";
    public bool Related => relation != null;
    public string RelationLabel => relation?.User is int u ? Directory.People.Single(p => p.Id == u).Email :
        relation?.Certificate is int c ? Directory.Certificates.Single(e => e.Id == c).ToString() : "";
    public void ResetRelation() { relation = null; adminSearch = ""; selectedLine = null; Refresh(); }
    public void FromUser()
    {
        if (!Users || SelectedLine == null) return;
        var id = SelectedLine.Id;
        Page = 5;
        relation = (id, null);
        Refresh();
    }
    public void FromCertificate()
    {
        if (!InventoryActions || SelectedEntry == null) return;
        var id = SelectedEntry.Id;
        Page = 5;
        relation = (null, id);
        Refresh();
    }
    internal Entry? SelectedEntry => Admin ? Directory.Certificates.FirstOrDefault(e => e.Data == Selected?.Item) : null;
    internal int? RelatedUser => relation?.User;
    internal int? RelatedEntry => relation?.Certificate;
    internal AccessDirectory RequireAdmin() => CanManage ? Directory : throw new UnauthorizedAccessException();
    public async Task PreviewUser()
    {
        if (!Users || !CanManage || SelectedLine is not { Active: true } line) return;
        Exit();
        await Start(line.Id);
    }
    internal async Task AfterEdit()
    {
        var change = RequireAdmin().Changes[0];
        var previous = selectedLine?.Id;
        if (Users) departments = null;
        ResetDirectory();
        if (DirectoryPanel) selectedLine = Lines.FirstOrDefault(l => l.Id == previous) ?? Lines.FirstOrDefault();
        History.Insert(0, $"{DateTime.Now:HH:mm:ss}     {change.Action}");
        if (ShowList) { Clear(); await Sync(); }
        else Refresh();
    }
    private IEnumerable<AdminLine> BuildLines()
    {
        if (!Management) yield break;
        var data = Directory;
        var day = DateOnly.FromDateTime(DateTime.Today);
        if (Users)
        {
            foreach (var p in data.People)
            {
                var items = data.ForPerson(p.Id, day);
                yield return new(p.Id, p.Name, p.Email, p.Department, items.Count.ToString(),
                    p.Active ? "Ativa" : "Bloqueada",
                    $"{p.Name}   •   {p.Computer}   •   " + (items.Count == 0 ? "Sem acesso ativo" : string.Join(", ", items.Select(c => c.Holder))), p.Active);
            }
        }
        else if (Licenses)
        {
            foreach (var plan in data.Subscriptions)
            {
                if (dueOnly && plan.End > day.AddDays(30)) continue;
                var used = data.Assigned(plan.Id).Length;
                var current = plan.End >= day;
                var state = !current ? "Vencida" : used == plan.Capacity ? "Sem vagas" : "Disponível";
                yield return new(plan.Id, plan.Product, plan.Supplier, $"{used} / {plan.Capacity}",
                    $"{plan.End:dd/MM/yyyy}", state, $"{plan.Product} · {plan.Supplier}", current);
            }
        }
        else if (Grants)
        {
            foreach (var g in data.Grants.Reverse())
            {
                if (relation?.User is int u && g.PersonId != u || relation?.Certificate is int c && g.EntryId != c) continue;
                var person = data.People.Single(p => p.Id == g.PersonId);
                var cert = data.Certificates.Single(e => e.Id == g.EntryId);
                var status = data.Status(g, day);
                if (dueOnly && (status != "Ativa" || g.Until > day.AddDays(30))) continue;
                yield return new(g.Id, person.Name, person.Email, cert.Data.Holder, $"{g.Until:dd/MM/yyyy}", status,
                    $"{person.Email} · {g.Computer} → {cert}   •   Motivo: {g.Reason}", status == "Ativa");
            }
        }
        else
        {
            int i = data.Changes.Count;
            foreach (var item in data.Changes)
                yield return new(i--, $"{item.At:dd/MM/yyyy HH:mm:ss}", item.Actor, item.Action, item.Target, "",
                    $"{item.Action}   •   {item.Target}", false);
        }
    }
    public AdminLine[] Lines => BuildLines().Where(MatchesPerson).Where(l =>
        $"{l.Name} {l.Subtitle} {l.Detail} {l.Status} {l.Description}".Contains(adminSearch.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
    public string CountLabel => $"{Lines.Length} registro(s)";
}
