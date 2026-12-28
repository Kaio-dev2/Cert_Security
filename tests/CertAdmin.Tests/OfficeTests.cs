using CertAdmin.Demo;
using CertSecurity.Core.Contracts;
using CertAdmin;
using Xunit;

public class OfficeTests
{
    [Fact]
    public async Task AccountingAndITHaveSeparateCertificates()
    {
        var vm = new Dashboard(new DemoCatalog());
        await vm.Enter();
        vm.Search = "Contabilidade Demo";
        Assert.Equal(3, vm.VisibleRows.Length);
        Assert.All(vm.VisibleRows, row => Assert.Contains(row.Item.Type, new[] { "e-CPF A1", "e-CNPJ A1" }));
        vm.Search = "TI Interna";
        Assert.Equal(3, vm.VisibleRows.Length);
        vm.TypeIndex = 3;
        Assert.Equal(2, vm.VisibleRows.Length);
        vm.TypeIndex = 4;
        Assert.Equal("Nina Campos", Assert.Single(vm.VisibleRows).Item.Holder);
        vm.Page = 4;
        vm.Department = "TI";
        Assert.Equal(3, vm.Lines.Length);
        vm.AdminSearch = "Igor";
        await vm.PreviewUser();
        var own = Assert.Single(vm.VisibleRows);
        Assert.Equal("Igor Barros", own.Item.Holder);
        Assert.Equal("Cliente TLS", own.Item.Type);
    }

    [Fact]
    public async Task ReviewLinksMatchTheirCounters()
    {
        var vm = new Dashboard(new DemoCatalog());
        await vm.EnterConsole();
        Assert.True(vm.Home);
        Assert.Equal(16, vm.MachineCount);
        Assert.Equal(8, vm.ActiveGrants);
        Assert.Equal(5, vm.Confirmed);
        vm.NeedsReview();
        Assert.Equal(3, vm.VisibleStations.Length);
        Assert.All(vm.VisibleStations, station => Assert.True(station.Pending));
        var pending = vm.VisibleStations.First();
        vm.OpenAssignment(pending.Certificate);
        Assert.True(vm.DeviceTab);
        Assert.Equal(pending.Computer, Assert.Single(vm.SelectedAssignments).Computer);
        Assert.All(vm.RecordEvents, text => Assert.Contains(pending.Certificate.Serial, text));
        vm.NearGrantView();
        Assert.Equal(vm.NearGrants, vm.Lines.Length);
        Assert.Equal(3, vm.Lines.Length);
        vm.LicenseView();
        Assert.Equal(vm.AttentionLicenses, vm.Lines.Length);
        Assert.Equal(2, vm.Lines.Length);
        vm.ShowAllDeadlines();
        Assert.Equal(3, vm.Lines.Length);
        vm.Exit();
        Assert.Empty(vm.Stations);
        Assert.Empty(vm.RecordEvents);
    }

    [Fact]
    public void ChangingWorkstationRequiresRevocationAndKeepsOldEvidence()
    {
        var data = new AccessDirectory();
        var day = DateOnly.FromDateTime(DateTime.Today);
        var p = data.SavePerson(null, "Ana", "ana@example.com", "Fiscal", "pc-01");
        var other = data.SavePerson(null, "Bia", "bia@example.com", "Fiscal", "PC-03");
        var entry = data.SaveCertificate(null, new("Cliente", "e-CNPJ A1", day.AddDays(80))
            { Issuer = "AC demo", Serial = "12AF", Issued = day });
        var g = data.SaveGrant(null, p.Id, entry.Id, day.AddDays(5), "Fiscal");
        data.SaveGrant(null, other.Id, entry.Id, day.AddDays(7), "Revisão");
        Assert.Equal(2, data.ActiveCount(entry.Id));
        Assert.Null(data.LastReport(g.Id));
        Assert.Throws<InvalidOperationException>(() => data.RecordInstallation(g.Id, "PC-02", DateTimeOffset.Now));
        data.RecordInstallation(g.Id, "PC-01", DateTimeOffset.Now);
        Assert.Throws<InvalidOperationException>(() => data.SavePerson(p.Id, p.Name, p.Email, p.Department, "PC-02"));
        data.Revoke(g.Id, "Troca de equipamento");
        Assert.Throws<InvalidOperationException>(() => data.SavePerson(p.Id, p.Name, p.Email, p.Department, "pc-03"));
        data.SavePerson(p.Id, p.Name, p.Email, p.Department, "PC-02");
        var old = data.Grants.Single(x => x.Id == g.Id);
        var snapshot = new Assignment(entry.Data, p, old, data.Status(old, day), data.LastReport(g.Id));
        Assert.True(snapshot.Review);
        Assert.Equal("PC-01", snapshot.Computer);
        var current = data.SaveGrant(null, p.Id, entry.Id, day.AddDays(5), "Novo computador");
        Assert.Equal("PC-02", current.Computer);
        Assert.Null(data.LastReport(current.Id));
    }
}
