using CertAdmin.Demo;
using CertSecurity.Core.Contracts;
using CertAdmin;
using Xunit;

public class ConsoleTests
{
    [Fact]
    public async Task FiltersCombineAndClear()
    {
        var vm = new Dashboard(new DemoCatalog());
        await vm.Enter();
        vm.Page = 4;
        vm.Department = "Fiscal";
        vm.AccountFilter = 1;
        vm.AccessFilter = 1;
        Assert.Equal("Pedro Lima", Assert.Single(vm.Lines).Name);
        Assert.Equal("Horizonte Engenharia", Assert.Single(vm.ProfileLinks).Label);
        vm.AccessFilter = 2;
        Assert.Equal(2, vm.Lines.Length);
        vm.AdminSearch = "Pedro Lima";
        Assert.Empty(vm.Lines);
        Assert.Null(vm.SelectedLine);
        vm.ClearDirectory();
        Assert.Equal(16, vm.Lines.Length);
        Assert.Equal(16, vm.Lines.Select(person => person.Subtitle).Distinct().Count());
        vm.AccessFilter = 2;
        Assert.Equal(8, vm.Lines.Length);
        vm.Page = 7;
        Assert.Equal(6, vm.SeatLimit);
        Assert.Equal(3, vm.Vacancies);
        Assert.Equal(1, vm.ExpiredPlans);
        Assert.Equal(2, vm.ProfileLinks.Count());
    }

    [Fact]
    public void LicensesEnforceCapacityAndBlockReleasesSeat()
    {
        var d = new AccessDirectory();
        var a = d.SavePerson(null, "A", "a@example.com", "Fiscal");
        var b = d.SavePerson(null, "B", "b@example.com", "Fiscal");
        var today = DateOnly.FromDateTime(DateTime.Today);
        var plan = d.SavePlan(null, "Demo", "Fornecedor", 1, today);
        d.SetSeat(plan.Id, a.Id, true);
        Assert.Throws<InvalidOperationException>(() => d.SetSeat(plan.Id, b.Id, true));
        Assert.Throws<InvalidOperationException>(() => d.DeletePlan(plan.Id));
        d.TogglePerson(a.Id);
        Assert.Empty(d.Assigned(plan.Id));
        Assert.Throws<InvalidOperationException>(() => d.SetSeat(plan.Id, a.Id, true));
        d.SetSeat(plan.Id, b.Id, true);
        d.SetSeat(plan.Id, b.Id, false);
        d.SavePlan(plan.Id, plan.Product, plan.Supplier, 2, today.AddDays(-1));
        Assert.Throws<InvalidOperationException>(() => d.SetSeat(plan.Id, b.Id, true));
        d.DeletePlan(plan.Id);
        Assert.Empty(d.Subscriptions);
    }

    [Fact]
    public async Task UserSessionCannotNavigateToLicenseAdministration()
    {
        var vm = new Dashboard(new DemoCatalog());
        await vm.Enter();
        Assert.Equal("Beatriz Rocha", Assert.Single(vm.CertificateLinks).Label);
        vm.Page = 4;
        await vm.PreviewUser();
        vm.Page = 7;
        Assert.False(vm.Licenses);
        Assert.Empty(vm.CertificateLinks);
        Assert.Empty(vm.ProfileLinks);
        Assert.Equal(0, vm.ActiveSeats);
    }
}
