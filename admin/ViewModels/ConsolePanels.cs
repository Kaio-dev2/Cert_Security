using CertAdmin.Demo;
using CertSecurity.Core.Contracts;

namespace CertAdmin;

public record LinkInfo(string Label, string Detail);

public sealed partial class Dashboard
{
    private string department = "";
    private int accountFilter;
    private int accessFilter;

    public bool Licenses => Admin && Page == 7;
    public bool DirectoryPanel => Users || Licenses;
    public bool LinkPanel => InventoryActions && HasSelection;
    public bool CanPreview => Users && SelectedLine?.Active == true;
    public bool CanAssign => CurrentPlan is { } plan && plan.End >= Today && Directory.Assigned(plan.Id).Length < plan.Capacity;
    public bool CanRelease => CurrentPlan is { } plan && Directory.Assigned(plan.Id).Length > 0;
    internal Subscription? CurrentPlan => Licenses && SelectedLine != null
        ? Directory.Subscriptions.SingleOrDefault(p => p.Id == SelectedLine.Id) : null;
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    public int ActiveSeats => Licenses ? Directory.Subscriptions.Where(p => p.End >= Today).Sum(p => Directory.Assigned(p.Id).Length) : 0;
    public int SeatLimit => Licenses ? Directory.Subscriptions.Where(p => p.End >= Today).Sum(p => p.Capacity) : 0;
    public int Vacancies => SeatLimit - ActiveSeats;
    public int ExpiredPlans => Licenses ? Directory.Subscriptions.Count(p => p.End < Today) : 0;
    public string PanelHeading => Users ? "Ficha do usuário" : "Contrato de licença";
    public string LinkHeading => Users ? "Certificados autorizados" : "Usuários vinculados";
    public string SecondaryHeading => Users ? "Licenças atribuídas" : "Disponibilidade";
    public string ProfileInfo => Users ? SelectedLine?.Detail ?? "" : CurrentPlan is { } p
        ? $"Vencimento em {p.End:dd/MM/yyyy}" : "";
    public IEnumerable<LinkInfo> ProfileLinks
    {
        get
        {
            if (SelectedLine == null || !DirectoryPanel) yield break;
            if (Licenses)
            {
                foreach (var person in Directory.Assigned(SelectedLine.Id))
                    yield return new(person.Name, person.Email);
            }
            else
            {
                foreach (var g in Directory.Grants.Where(g => g.PersonId == SelectedLine.Id && Directory.Status(g, Today) == "Ativa"))
                    yield return new(Directory.Certificates.Single(c => c.Id == g.EntryId).Data.Holder, $"Acesso até {g.Until:dd/MM/yyyy}");
            }
        }
    }
    public string SecondaryInfo
    {
        get
        {
            if (CurrentPlan is { } plan)
                return plan.End < Today ? "Contrato vencido" : $"{plan.Capacity - Directory.Assigned(plan.Id).Length} de {plan.Capacity} vagas livres";
            if (!Users || SelectedLine == null) return "";
            var list = Directory.PlansFor(SelectedLine.Id);
            return list.Length == 0 ? "Nenhuma licença" :
                string.Join("\n", list.Select(s => $"{s.Product} · {s.End:dd/MM/yyyy}"));
        }
    }
    public LinkInfo[] CertificateLinks => SelectedEntry is { } entry
        ? Directory.Grants.Where(g => g.EntryId == entry.Id && Directory.Status(g, Today) == "Ativa")
            .Select(g => new LinkInfo(Directory.People.Single(u => u.Id == g.PersonId).Name, $"Até {g.Until:dd/MM/yyyy}")).ToArray()
        : [];
    public bool NoProfileLinks => !ProfileLinks.Any();
    public bool NoCertificateLinks => ActiveCount == 0;
    public bool NoLines => !Lines.Any();
    private string[]? departments;
    public string[] Departments => departments ??= catalog is DemoCatalog
        ? ["Todos os setores", .. Directory.People.Select(p => p.Department).Distinct().Order()]
        : ["Todos os setores"];
    public string Department
    {
        get => department == "" ? "Todos os setores" : department;
        set
        {
            if (value == null || value == Department) return;
            department = value == "Todos os setores" ? "" : value;
            SelectResult();
        }
    }
    public int AccountFilter
    {
        get => accountFilter;
        set { if (value >= 0 && accountFilter != value) { accountFilter = value; SelectResult(); } }
    }
    public int AccessFilter
    {
        get => accessFilter;
        set { if (value >= 0 && accessFilter != value) { accessFilter = value; SelectResult(); } }
    }
    private bool MatchesPerson(AdminLine line) => !Users ||
        ((department.Length == 0 || department == line.Detail) &&
         (accountFilter == 0 || line.Active == (accountFilter == 1)) &&
         (accessFilter == 0 || (line.Extra != "0") == (accessFilter == 1)));
    private void ResetDirectory()
    {
        dueOnly = false;
        adminSearch = department = "";
        accountFilter = accessFilter = 0;
        selectedLine = null;
    }
    public void ClearDirectory() { ResetDirectory(); SelectResult(); }
    private void SelectResult()
    {
        selectedLine = Lines.FirstOrDefault();
        Refresh();
    }
}
