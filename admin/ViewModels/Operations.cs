using CertAdmin.Demo;
using CertSecurity.Core.Contracts;

namespace CertAdmin;

public record Assignment(Certificate Certificate, Person User, Grant Permission,
    string Status, DateTimeOffset? Report)
{
    public string Computer => Permission.Computer.Length == 0 ? "Sem computador" : Permission.Computer;
    public string Until => Permission.Until.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
    public bool Review => Report != null && Status != "Ativa";
    public bool Pending => Report == null && Status == "Ativa";
    public string Installation => Review ? "Verificar remoção" : Pending ? "Sem confirmação" :
        Report == null ? "Sem registro" : "Instalado";
    public string Seen => Report is { } time ? $"Registro simulado · {time:dd/MM HH:mm}" : "Sem registro do agente";
    public string Action => Review ? "Confira no computador se a instalação anterior foi removida." :
        Pending ? "Verifique a instalação no perfil Windows do funcionário." :
        Status == "Ativa" ? "Acompanhe o prazo da autorização." : "Acesso encerrado.";
}

public sealed partial class Dashboard
{
    private int propertyTab;
    public bool Home => Admin && Page == 8;
    public bool CanSync => Home || ShowList;
    public int Navigation
    {
        get => Page == 8 ? 0 : Page + 1;
        set { if (value >= 0) Page = value == 0 ? 8 : value - 1; }
    }
    public async Task EnterConsole()
    {
        await Enter();
        if (Admin) Page = 8;
    }
    public bool SummaryTab => propertyTab == 0 || !Admin;
    public bool DeviceTab => propertyTab == 1 && Admin;
    public bool LogTab => propertyTab == 2 && Admin;
    public void SummaryView() { propertyTab = 0; Refresh(); }
    public void DeviceView() { propertyTab = 1; Refresh(); }
    public void LogView() { propertyTab = 2; Refresh(); }
    public void InventoryView() { Page = 0; SummaryView(); }
    public void NearExpiryView() { Page = 1; WarningOnly(); SummaryView(); }
    public void RenewalsView() { Page = 1; SummaryView(); }
    public void UserView() => Page = 4;
    private bool dueOnly;
    public bool DueOnly => dueOnly && (Grants || Licenses);
    public string DueLabel => Grants ? "Acessos vigentes com fim em até 30 dias" : "Licenças vencidas ou com fim em até 30 dias";
    public void LicenseView() { Page = 7; dueOnly = true; SelectResult(); }
    public void NearGrantView() { Page = 5; dueOnly = true; SelectResult(); }
    public void ShowAllDeadlines() { dueOnly = false; SelectResult(); }
    public void GrantView() => Page = 5;
    public void OpenRecord(Certificate item)
    {
        if (!Admin) return;
        Page = 0;
        Details = true;
        Clear();
        Selected = rows.FirstOrDefault(r => r.Item == item);
        SummaryView();
    }
    public void OpenAssignment(Certificate item)
    {
        if (!Admin) return;
        OpenRecord(item);
        DeviceView();
    }
    public string WorkDate => DateTime.Today.ToString("dd 'de' MMMM 'de' yyyy", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
    public Row[] Deadlines => Home ? rows.OrderBy(r => r.Days).ToArray() : [];
    public IEnumerable<Assignment> Assignments
    {
        get
        {
            if (!Admin) yield break;
            foreach (var g in Directory.Grants)
            {
                var entry = Directory.Certificates.Single(e => e.Id == g.EntryId);
                var user = Directory.People.Single(p => p.Id == g.PersonId);
                yield return new(entry.Data, user, g, Directory.Status(g, Today), Directory.LastReport(g.Id));
            }
        }
    }
    public Assignment[] Stations => Assignments.Where(a => a.Status == "Ativa" || a.Review)
        .OrderByDescending(a => a.Review).ThenByDescending(a => a.Pending).ThenBy(a => a.Permission.Until).ToArray();
    public Assignment[] SelectedAssignments => Assignments.Where(a => a.Certificate == Selected?.Item)
        .OrderByDescending(a => a.Permission.Id).ToArray();
    public bool NoAssignments => SelectedAssignments.Length == 0;
    private bool pendingOnly;
    public string StationFilterLabel => pendingOnly ? "Mostrar todas" : "Somente pendências";
    public void NeedsReview() { pendingOnly = true; Refresh(); }
    public void PendingView() { pendingOnly = !pendingOnly; Refresh(); }
    public void ExpiredView() { Page = 0; ExpiredOnly(); SummaryView(); }
    public Assignment[] VisibleStations => pendingOnly ? Stations.Where(a => a.Pending || a.Review).ToArray() : Stations;
    public bool NoStations => VisibleStations.Length == 0;
    public int MachineCount => Admin ? Directory.People.Count(p => p.Computer.Length > 0) : 0;
    public int PendingCount => Stations.Count(a => a.Review || a.Pending);
    public int Confirmed => Stations.Count(a => !a.Review && !a.Pending);
    public int ActiveGrants => Stations.Count(a => a.Status == "Ativa");
    public int NearGrants => Stations.Count(a => a.Status == "Ativa" && a.Permission.Until <= Today.AddDays(30));
    public int AttentionLicenses => Admin ? Directory.Subscriptions.Count(s => s.End <= Today.AddDays(30)) : 0;
    public string UserComputer => Users && SelectedLine != null
        ? Directory.People.FirstOrDefault(p => p.Id == SelectedLine.Id)?.Computer is { Length: > 0 } pc ? pc : "Não cadastrado" : "";
    public string ComputerSummary => SelectedAssignments.FirstOrDefault(a => a.Status == "Ativa") is { } a
        ? $"{a.Computer} · {a.Installation}" : "Sem autorização vigente";
    public string CertLabel => Selected?.Personal == true ? "Pessoa física" : "Pessoa jurídica";
    public string Period => $"{Selected?.Lifetime} dias";
    public string[] RecordEvents => SelectedEntry is { } entry ? Directory.Changes
        .Where(c => c.EntryId == entry.Id)
        .Select(c => $"{c.At:dd/MM HH:mm}   {c.Action}\n{c.Actor} · {c.Target}").ToArray() : [];
}
