using CertAdmin.Demo;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CertSecurity.Core.Contracts;
using System.Globalization;

namespace CertAdmin;

public partial class MainWindow
{
    private async void Manage(object? sender, Avalonia.Interactivity.RoutedEventArgs args)
    {
        if (sender is not Button { Tag: string action } || DataContext is not Dashboard { CanManage: true } vm) return;
        var dialog = new AdminDialog(vm, action) { RequestedThemeVariant = ActualThemeVariant };
        if (await dialog.ShowDialog<bool>(this)) await vm.AfterEdit();
    }
}

internal sealed partial class AdminDialog : Window
{
    private readonly StackPanel form = new() { Spacing = 9, Margin = new Thickness(24) };
    private readonly TextBlock error = new() { Foreground = Brushes.IndianRed, TextWrapping = TextWrapping.Wrap };
    private readonly Button save = new() { Content = "Salvar", IsDefault = true };
    private readonly AccessDirectory data;
    private readonly CultureInfo br = CultureInfo.GetCultureInfo("pt-BR");

    public AdminDialog(Dashboard vm, string action)
    {
        data = vm.RequireAdmin();
        Width = 480;
        MaxHeight = 640;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = new ScrollViewer { Content = form };
        var heading = new TextBlock { FontSize = 18, FontWeight = FontWeight.SemiBold };
        form.Children.Add(heading);
        Note("Demonstração em memória. Use somente dados fictícios.");
        var id = vm.SelectedLine?.Id;
        var operation = action switch
        {
            "certificate" => CertificateForm(null),
            "editCertificate" => CertificateForm(vm.SelectedEntry!),
            "deleteCertificate" => RemoveCertificate(vm.SelectedEntry!),
            "toggle" => PersonAction(id!.Value, false),
            "deletePerson" => PersonAction(id!.Value, true),
            "grant" => GrantForm(null, vm.RelatedUser, vm.SelectedEntry?.Id is int key && vm.ShowList ? key : vm.RelatedEntry),
            "revokeAll" => BulkRevocation(vm.SelectedEntry!),
            "revoke" => Revoke(id!.Value),
            "new" when vm.Licenses => PlanForm(null),
            "edit" when vm.Licenses => PlanForm(vm.CurrentPlan!),
            "assign" => SeatForm(vm.CurrentPlan!, true),
            "release" => SeatForm(vm.CurrentPlan!, false),
            "removePlan" => RemovePlan(vm.CurrentPlan!),
            "new" when vm.Users => PersonForm(null),
            "edit" when vm.Users => PersonForm(data.People.Single(p => p.Id == id)),
            "new" => GrantForm(null, vm.RelatedUser, vm.RelatedEntry),
            "edit" => GrantForm(data.Grants.Single(g => g.Id == id), null, null),
            _ => throw new InvalidOperationException()
        };
        heading.Text = Title;
        save.Background = Brush.Parse(action is "revokeAll" or "revoke" or "deletePerson" or "deleteCertificate" ? "#AA263C" : "#165EBC");
        save.Foreground = Brushes.White;
        save.IsDefault = action is "new" or "edit" or "certificate" or "editCertificate";
        form.Children.Add(error);
        var cancel = new Button { Content = "Cancelar", IsCancel = true };
        cancel.Click += (_, _) => Close(false);
        save.Click += (_, _) =>
        {
            try
            {
                vm.RequireAdmin();
                operation();
                Close(true);
            }
            catch (Exception ex) when (ex is InvalidOperationException or FormatException) { error.Text = ex.Message; }
        };
        form.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10, Children = { cancel, save } });
    }

    private void Note(string value) => form.Children.Add(new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, FontSize = 13 });
    private TextBox Input(string label, string value = "")
    {
        Note(label);
        var field = new TextBox { Text = value, MaxLength = 120 };
        form.Children.Add(field);
        return field;
    }
    private ComboBox Choices<T>(string label, IEnumerable<T> options, T? current) where T : class
    {
        Note(label);
        var list = new ComboBox { ItemsSource = options.ToArray(), SelectedItem = current,
            PlaceholderText = "Selecione…", HorizontalAlignment = HorizontalAlignment.Stretch };
        form.Children.Add(list);
        return list;
    }
    private DateOnly ReadDate(TextBox field) =>
        DateOnly.TryParseExact(field.Text, "dd/MM/yyyy", br, DateTimeStyles.None, out var date)
        ? date : throw new FormatException("Informe as datas no formato dia/mês/ano.");
    private Action PersonForm(Person? person)
    {
        Title = person == null ? "Novo usuário" : "Editar usuário";
        var name = Input("Nome completo", person?.Name ?? "");
        var email = Input("E-mail", person?.Email ?? "");
        email.IsReadOnly = data.Grants.Any(g => g.PersonId == person?.Id);
        var dept = Input("Departamento", person?.Department ?? "");
        var pc = Input("Computador de trabalho (ex.: PC-FISCAL-01)", person?.Computer ?? "");
        Note("A troca de computador exige a revogação prévia dos acessos vigentes.");
        return () => data.SavePerson(person?.Id, name.Text ?? "", email.Text ?? "", dept.Text ?? "", pc.Text ?? "");
    }
    private Action PersonAction(int id, bool delete)
    {
        var person = data.People.Single(p => p.Id == id);
        var verb = delete ? "Excluir" : person.Active ? "Bloquear" : "Reativar";
        Title = $"{verb} usuário";
        Note(person.ToString());
        Note(delete ? "A exclusão só é permitida para contas sem histórico de acesso." :
            person.Active ? "O bloqueio revoga os acessos vigentes e libera as vagas de software." : "Os acessos anteriores continuarão revogados.");
        save.Content = verb;
        return () => { if (delete) data.DeletePerson(id); else data.TogglePerson(id); };
    }
    private Action CertificateForm(Entry? entry)
    {
        var cert = entry?.Data;
        Title = cert == null ? "Cadastrar certificado" : "Editar certificado";
        var linked = data.Grants.Any(g => g.EntryId == entry?.Id);
        if (linked) Note("Este registro tem histórico. Altere apenas o nome de exibição.");
        var holder = Input("Titular", cert?.Holder ?? "");
        var type = Choices("Tipo", Certificate.Types, cert?.Type);
        var issuer = Input("Emissor", cert?.Issuer ?? "");
        var serial = Input("Número de série (hexadecimal)", cert?.Serial ?? "");
        var issued = Input("Emissão (dd/mm/aaaa)", cert?.Issued?.ToString("dd/MM/yyyy", br) ?? "");
        var expires = Input("Vencimento (dd/mm/aaaa)", cert?.Expires.ToString("dd/MM/yyyy", br) ?? "");
        type.IsEnabled = !linked;
        issuer.IsReadOnly = serial.IsReadOnly = issued.IsReadOnly = expires.IsReadOnly = linked;
        return () => data.SaveCertificate(entry?.Id, new Certificate(holder.Text ?? "", type.SelectedItem as string ?? "", ReadDate(expires))
            { Serial = serial.Text ?? "", Issuer = issuer.Text ?? "", Issued = ReadDate(issued) });
    }
    private Action RemoveCertificate(Entry entry)
    {
        Title = "Excluir cadastro de certificado";
        Note(entry.ToString());
        Note("Esta ação exclui apenas metadados sem histórico de autorizações.");
        save.Content = "Excluir";
        return () => data.DeleteCertificate(entry.Id);
    }
    private Action GrantForm(Grant? grant, int? user, int? cert)
    {
        Title = grant == null ? "Conceder acesso" : "Editar autorização";
        var users = data.People.Where(p => p.Active).ToArray();
        var entries = data.Certificates.Where(c => c.Data.Expires >= DateOnly.FromDateTime(DateTime.Today)).ToArray();
        var person = Choices("Usuário", users, users.FirstOrDefault(p => p.Id == (grant?.PersonId ?? user)));
        var device = new TextBlock { FontSize = 12 };
        form.Children.Add(device);
        void ShowDevice() => device.Text = person.SelectedItem is Person { Computer.Length: > 0 } p
            ? $"Computador de destino: {p.Computer}" : "Vincule um computador na ficha do usuário.";
        person.SelectionChanged += (_, _) => ShowDevice();
        ShowDevice();
        var entry = Choices("Certificado", entries, entries.FirstOrDefault(c => c.Id == (grant?.EntryId ?? cert)));
        person.IsEnabled = grant == null && user == null;
        entry.IsEnabled = grant == null && cert == null;
        var hint = new TextBlock { FontSize = 12 };
        form.Children.Add(hint);
        void UpdateHint() => hint.Text = entry.SelectedItem is Entry e ? $"Limite do certificado: {e.Data.Expires:dd/MM/yyyy}" : "Apenas certificados não vencidos.";
        entry.SelectionChanged += (_, _) => UpdateHint();
        UpdateHint();
        var until = Input("Acesso até (dd/mm/aaaa)", grant?.Until.ToString("dd/MM/yyyy", br) ?? "");
        var reason = Input("Justificativa", grant?.Reason ?? "");
        save.Content = grant == null ? "Conceder" : "Salvar";
        return () =>
        {
            if (person.SelectedItem is not Person p || entry.SelectedItem is not Entry c)
                throw new InvalidOperationException("Selecione um usuário ativo e um certificado válido.");
            if (p.Computer.Length == 0) throw new InvalidOperationException("Cadastre o computador do usuário.");
            data.SaveGrant(grant?.Id, p.Id, c.Id, ReadDate(until), reason.Text ?? "");
        };
    }
    private Action BulkRevocation(Entry entry)
    {
        Title = "Revogar todos os acessos";
        Note(entry.ToString());
        Note($"Acessos ativos a revogar: {data.ActiveCount(entry.Id)}. Esta ação afeta apenas este certificado. A liberação futura exigirá novas autorizações.");
        var reason = Input("Motivo da revogação em lote");
        save.Content = "Revogar todos";
        return () => data.RevokeAll(entry.Id, reason.Text ?? "");
    }
    private Action Revoke(int id)
    {
        Title = "Revogar autorização";
        var grant = data.Grants.Single(g => g.Id == id);
        Note($"{data.People.Single(p => p.Id == grant.PersonId)} → {data.Certificates.Single(c => c.Id == grant.EntryId)}");
        Note("Uma nova concessão será necessária para devolver o acesso.");
        var reason = Input("Motivo da revogação");
        save.Content = "Revogar";
        return () => data.Revoke(id, reason.Text ?? "");
    }
}
