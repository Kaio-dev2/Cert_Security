using System.Collections.ObjectModel;
using System.ComponentModel;
using CertSecurity.Core.Contracts;

namespace CertAdmin;

public record Row(Certificate Item, DateOnly Today)
{
    public Validity Status => Item.StatusOn(Today);
    public bool Personal => Item.Type is "e-CPF A1" or "Cliente TLS" or "S/MIME";
    public int Days => Item.Expires.DayNumber - Today.DayNumber;
    public string Issued => Item.Issued?.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture) ?? "—";
    public int Lifetime => Item.Issued is { } start ? Item.Expires.DayNumber - start.DayNumber : 0;
    public double Elapsed => Lifetime > 0 ? Math.Clamp(100.0 * (Lifetime - Days) / Lifetime, 0, 100) : 0;
    public string RelativeDays => Days switch
    {
        -1 => "Há 1 dia", 0 => "Hoje", 1 => "Amanhã",
        < 0 => $"Há {-Days} dias", _ => $"Em {Days} dias"
    };
    public string Deadline => Days switch
    {
        0 => "Vence hoje", 1 => "Vence amanhã", -1 => "Venceu ontem",
        < 0 => $"Venceu há {-Days} dias", _ => $"Vence em {Days} dias"
    };
    public string Advice => Expired ? "Solicite a substituição ao administrador antes de usar este certificado."
        : Warning ? "Solicite a renovação ao administrador antes do vencimento."
        : "Este certificado vence em mais de 30 dias.";
    public string Date => Item.Expires.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
    public bool Warning => Status == Validity.Expiring;
    public bool Expired => Status == Validity.Expired;
    public string Label => Warning ? "A vencer" : Expired ? "Vencido" : "Válido";
}

public sealed partial class Dashboard(ICertificateCatalog catalog, TimeProvider? timeProvider = null) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Refresh() => PropertyChanged?.Invoke(this, new(null));

    private CancellationTokenSource? session;
    private Row[] rows = [];
    private string search = "";
    private int page;
    private Validity? filter;
    private Row? selected;
    public Row? Selected
    {
        get => selected;
        set
        {
            if (value == null || selected == value || !VisibleRows.Contains(value)) return;
            selected = value;
            Refresh();
        }
    }
    private int typeIndex;
    private int sortColumn = -1;
    private bool descending;
    private bool compact = true;
    private bool details = true;
    private bool recent = true;
    public bool Compact { get => compact; set { if (compact != value) { compact = value; Refresh(); } } }
    public bool Details { get => details; set { if (details != value) { details = value; Refresh(); } } }
    public bool Recent { get => recent; set { if (recent != value) { recent = value; Refresh(); } } }
    public bool ShowRecent => recent && Overview;
    public bool ShowDetails => details && ShowList;
    public void ToggleDetails() => Details = !Details;
    public void OpenHistory() => Page = 2;
    public IEnumerable<string> Latest => History.Take(3);
    public IReadOnlyList<string> TypeOptions { get; } = ["Todos os tipos", .. Certificate.Types];
    public int TypeIndex
    {
        get => typeIndex;
        set { if (typeIndex != value && value >= 0 && value < TypeOptions.Count) { typeIndex = value; ApplyFilters(); } }
    }
    public bool All => filter == null;
    public void ShowAll() { filter = null; ApplyFilters(); }
    public void SortHolder() => Sort(0);
    public void SortType() => Sort(Certificates ? 2 : 1);
    public void SortDate() => Sort(2);
    public void SortStatus() => Sort(3);
    private void Sort(int column)
    {
        descending = column == sortColumn && !descending;
        sortColumn = column;
        ApplyFilters();
    }
    private string Arrow(int column) => column != sortColumn ? "" : descending ? "  ↓" : "  ↑";
    public string HolderHeading => "Titular" + Arrow(0);
    public string TypeHeading => Certificates ? "Prazo" : "Tipo" + Arrow(1);
    public string DateHeading => "Validade" + Arrow(2);
    public string StatusHeading => "Situação" + Arrow(3);
    public bool HasSelection => selected != null;
    public bool Filtered => typeIndex != 0 || filter.HasValue || !string.IsNullOrWhiteSpace(search);
    public bool OnlyValid => filter == Validity.Valid;
    public bool OnlyWarning => filter == Validity.Expiring;
    public bool OnlyExpired => filter == Validity.Expired;
    public void Clear() { typeIndex = 0; search = ""; filter = null; ApplyFilters(); }
    public void ValidOnly() => Toggle(Validity.Valid);
    public void WarningOnly() => Toggle(Validity.Expiring);
    public void ExpiredOnly() => Toggle(Validity.Expired);
    private void Toggle(Validity value)
    {
        filter = filter == value ? null : value;
        ApplyFilters();
    }
    private void ApplyFilters()
    {
        var term = search.Trim();
        var hits = rows.Where(r =>
            (typeIndex == 0 || r.Item.Type == TypeOptions[typeIndex]) && (filter == null || r.Status == filter) &&
            (r.Item.Holder.Contains(term, StringComparison.OrdinalIgnoreCase) ||
             r.Item.Issuer.Contains(term, StringComparison.OrdinalIgnoreCase) ||
             r.Item.Type.Contains(term, StringComparison.OrdinalIgnoreCase) ||
             r.Item.Serial.Replace(" ", "").Contains(term.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)));
        hits = sortColumn switch
        {
            0 => hits.OrderBy(r => r.Item.Holder),
            1 => hits.OrderBy(r => r.Item.Type),
            2 => hits.OrderBy(r => r.Item.Expires),
            3 => hits.OrderBy(r => r.Status),
            _ => hits
        };
        VisibleRows = (descending ? hits.Reverse() : hits).ToArray();
        selected = VisibleRows.FirstOrDefault(r => r.Item == selected?.Item) ?? VisibleRows.FirstOrDefault();
        Refresh();
    }

    public bool SignedIn => session != null && verified;
    public bool Busy { get; private set; }
    public bool Dark { get; set; }
    public string Feedback { get; private set; } = "";
    public ObservableCollection<string> History { get; } = new();
    public int Page
    {
        get => page;
        set { if (page != value && value >= 0 && (value < 4 || Admin)) { ResetDirectory(); relation = null; page = value; if (DirectoryPanel) selectedLine = Lines.FirstOrDefault(); sortColumn = page == 1 ? 2 : -1; descending = false; Clear(); } }
    }
    public bool Overview => page == 0;
    public bool Certificates => page == 1;
    public bool ShowList => page <= 1;
    public bool Activity => page == 2;
    public bool Settings => page == 3;
    public string Title => page switch
    {
        1 => "Agenda de vencimentos", 2 => "Histórico da sessão", 3 => "Preferências", 4 => "Usuários", 5 => "Autorizações", 6 => "Registro de alterações", 7 => "Licenças de software", 8 => "Visão geral", _ => "Inventário de certificados"
    };

    public string Search
    {
        get => search;
        set { if (search != value) { search = value ?? ""; ApplyFilters(); } }
    }
    public Row[] VisibleRows { get; private set; } = [];
    public string ResultCount => $"Exibindo {VisibleRows.Length} de {Total} certificados";
    public int Valid => Total - Expiring - Expired;
    public int[] Distribution => [Valid, Expiring, Expired];
    public bool Empty => !Busy && VisibleRows.Length == 0;
    public int Total => rows.Length;
    public int Expiring => rows.Count(r => r.Warning);
    public int Expired => rows.Count(r => r.Expired);

    public Task Enter() => Start(null);
    private async Task Start(int? personId)
    {
        if (session != null) return;
        verified = false;
        started = lastInput = checkedAt = clock.GetTimestamp();
        LoginStatus = "";
        viewer = personId;
        session = new();
        if (Demo) History.Insert(0, $"{DateTime.Now:HH:mm:ss}     Sessão de demonstração iniciada");
        await Sync();
    }

    public async Task Sync()
    {
        if (session == null || Busy) return;
        var token = session.Token;
        Busy = true;
        Feedback = "Consultando catálogo…";
        Refresh();
        try
        {
            var items = viewer is int userId ? Directory.ForPerson(userId, DateOnly.FromDateTime(DateTime.Today)) : await catalog.ListMineAsync(token);
            token.ThrowIfCancellationRequested();
            if (!Demo && ExpireIfNeeded()) return;
            checkedAt = clock.GetTimestamp();
            var today = DateOnly.FromDateTime(Demo ? DateTime.Today : clock.GetUtcNow().UtcDateTime);
            rows = items.Select(c => new Row(c, today)).ToArray();
            verified = true;
            Feedback = $"Última atualização às {DateTime.Now:HH:mm:ss}";
            History.Insert(0, $"{DateTime.Now:HH:mm:ss}     Consulta • {Total} certificados");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception)
        {
            if (token.IsCancellationRequested) return;
            if (!Demo)
            {
                EndProtectedSession("Falha ao validar o acesso. Verifique o certificado e a conexão com a TI.");
                Feedback = "Falha na atualização.";
                return;
            }
            rows = [];
            Feedback = "Falha na atualização. Tente sincronizar novamente.";
            History.Insert(0, $"{DateTime.Now:HH:mm:ss}     Falha na sincronização");
        }
        finally
        {
            if (!token.IsCancellationRequested) { Busy = false; ApplyFilters(); }
        }
    }

    public void Exit()
    {
        verified = false;
        LoginStatus = "";
        session?.Cancel();
        session?.Dispose();
        session = null;
        viewer = null;
        selectedLine = null;
        relation = null;
        ResetDirectory();
        rows = [];
        History.Clear();
        page = 0;
        propertyTab = 0;
        pendingOnly = false;
        sortColumn = -1;
        descending = false;
        Feedback = "";
        Busy = false;
        Clear();
    }
}
