using CertAdmin.Demo;
using CertSecurity.Core.Contracts;
using CertAdmin;
using Xunit;

public class DashboardTests
{
    [Theory]
    [InlineData(-1, Validity.Expired)]
    [InlineData(0, Validity.Expiring)]
    [InlineData(30, Validity.Expiring)]
    [InlineData(31, Validity.Valid)]
    public void ExpiryBoundaries(int days, Validity expected)
    {
        var today = new DateOnly(2026, 12, 1);
        Assert.Equal(expected, new Certificate("Teste", "A1", today.AddDays(days)).StatusOn(today));
    }

    [Fact]
    public async Task SearchAndSignOut()
    {
        var vm = new Dashboard(new DemoCatalog());
        await vm.Sync();
        Assert.Empty(vm.History);
        await vm.Enter();
        Assert.Equal(10, vm.Total);
        Assert.Equal(3, vm.Expiring);
        Assert.Equal(1, vm.Expired);
        vm.Page = 1;
        vm.Search = "cpf";
        Assert.Equal(new[] { "Marina Costa", "Rafael Souza" }, vm.VisibleRows.Select(r => r.Item.Holder).Order());
        vm.Search = "inexistente";
        Assert.True(vm.Empty);
        vm.Exit();
        Assert.True(vm.Overview);
        Assert.Empty(vm.Search);
        Assert.Empty(vm.History);
        Assert.Empty(vm.VisibleRows);
    }

    private sealed class Delayed : ICertificateCatalog
    {
        public TaskCompletionSource<IReadOnlyList<Certificate>> Response { get; } = new();
        public Task<IReadOnlyList<Certificate>> ListMineAsync(CancellationToken cancellation) => Response.Task;
    }

    [Fact]
    public async Task LateResponseCannotRestoreSession()
    {
        var catalog = new Delayed();
        var vm = new Dashboard(catalog);
        var request = vm.Enter();
        Assert.True(vm.Busy);
        vm.Exit();
        catalog.Response.SetResult([new("Teste", "A1", DateOnly.MaxValue)]);
        await request;
        Assert.False(vm.SignedIn);
        Assert.False(vm.Busy);
        Assert.Empty(vm.History);
        Assert.Empty(vm.VisibleRows);
    }

    [Fact]
    public async Task ErrorsDoNotExposeServerDetails()
    {
        var catalog = new Delayed();
        catalog.Response.SetException(new IOException("internal"));
        var vm = new Dashboard(catalog);
        await vm.Enter();
        Assert.False(vm.Busy);
        Assert.DoesNotContain("internal", vm.Feedback);
        Assert.Contains("Falha", vm.Feedback);
    }

    [Fact]
    public async Task StatusFiltersCombineWithSearchAndResetOnExit()
    {
        var vm = new Dashboard(new DemoCatalog());
        await vm.Enter();
        Assert.Equal(new[] { 6, 3, 1 }, vm.Distribution);
        vm.ExpiredOnly();
        Assert.True(Assert.Single(vm.VisibleRows).Expired);
        Assert.Equal(vm.VisibleRows[0], vm.Selected);
        vm.Search = "cpf";
        Assert.Null(vm.Selected);
        vm.ExpiredOnly();
        Assert.True(vm.Selected!.Personal);
        vm.Clear();
        vm.WarningOnly();
        Assert.True(vm.Selected!.Warning);
        vm.Exit();
        Assert.Null(vm.Selected);
        Assert.False(vm.Filtered);
    }

    [Fact]
    public async Task RefreshKeepsSelectedCertificateIfStillVisible()
    {
        var vm = new Dashboard(new DemoCatalog());
        await vm.Enter();
        vm.ValidOnly();
        var row = vm.VisibleRows.Last();
        vm.Selected = row;
        await vm.Sync();
        Assert.Equal(row, vm.Selected);
        vm.ExpiredOnly();
        Assert.NotEqual(row, vm.Selected);
    }

    [Fact]
    public async Task SerialSearchAndTypeFiltersCanBeCleared()
    {
        var vm = new Dashboard(new DemoCatalog());
        await vm.Enter();
        vm.TypeIndex = 1;
        Assert.Equal(5, vm.VisibleRows.Length);
        vm.Search = "7a914d06";
        Assert.Equal("Aurora Logística", Assert.Single(vm.VisibleRows).Item.Holder);
        vm.TypeIndex = 2;
        Assert.True(vm.Empty);
        Assert.Null(vm.Selected);
        vm.Clear();
        Assert.Equal(vm.Total, vm.VisibleRows.Length);
        Assert.False(vm.Filtered);
    }

    [Fact]
    public async Task AgendaSortsByExpirationAndKeepsSelection()
    {
        var vm = new Dashboard(new DemoCatalog());
        await vm.Enter();
        vm.Page = 1;
        Assert.True(vm.VisibleRows.First().Expired);
        var selected = vm.Selected;
        vm.SortDate();
        Assert.True(vm.VisibleRows.Last().Expired);
        Assert.Equal(selected, vm.Selected);
        vm.SortHolder();
        Assert.Equal("Aurora Logística", vm.VisibleRows.First().Item.Holder);
        vm.ToggleDetails();
        Assert.False(vm.ShowDetails);
        vm.OpenHistory();
        Assert.True(vm.Activity);
    }
}
