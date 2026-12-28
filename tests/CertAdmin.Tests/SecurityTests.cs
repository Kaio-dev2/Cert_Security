using CertSecurity.Core;
using CertAdmin.Demo;
using System.Text.Json;
using CertSecurity.Core.Contracts;
using CertAdmin;
using Xunit;

public class SecurityTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static Certificate Item(string name) => new(name, "e-CNPJ A1", DateOnly.FromDateTime(Now.UtcDateTime).AddDays(20))
    { Issued = DateOnly.FromDateTime(Now.UtcDateTime).AddDays(-3), Issuer = "Demo", Serial = Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(name)) };

    [Fact]
    public void DefaultNeverSelectsDemoImplicitly()
    {
        Assert.IsType<CorporateCatalog>(App.CreateCatalog([]));
        Assert.IsType<CorporateCatalog>(App.CreateCatalog(["--invalid"]));
#if DEBUG
        Assert.IsType<DemoCatalog>(App.CreateCatalog(["--demo"]));
#else
        Assert.IsType<CorporateCatalog>(App.CreateCatalog(["--demo"]));
#endif
    }

    [Theory]
    [InlineData("http://host")]
    [InlineData("https://name@host")]
    [InlineData("https://host/other")]
    [InlineData("https://host/?user=1")]
    [InlineData(null)]
    public void RejectsInvalidCatalogOrigin(string? origin) =>
        Assert.Throws<InvalidOperationException>(() => CorporateCatalog.Endpoint(origin));

    private sealed class TestClock : TimeProvider
    {
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Ticks;
        public long Ticks { get; set; }
    }
    private sealed class FakeCatalog : ICertificateCatalog
    {
        public bool Denied { get; set; }
        public Task<IReadOnlyList<Certificate>> ListMineAsync(CancellationToken cancellation) =>
            Denied ? throw new UnauthorizedAccessException("private details") :
            Task.FromResult<IReadOnlyList<Certificate>>([Item("private")]);
    }

    [Fact]
    public async Task RevokedAccessClearsPreviousResponse()
    {
        var source = new FakeCatalog();
        var clock = new TestClock();
        var vm = new Dashboard(source, clock);
        await vm.EnterConsole();
        Assert.True(vm.SignedIn);
        Assert.False(vm.Admin);
        Assert.False(vm.CanCopy);
        Assert.Single(vm.VisibleRows);
        source.Denied = true;
        clock.Ticks = TimeSpan.FromSeconds(30).Ticks;
        await vm.CheckSession();
        Assert.False(vm.SignedIn);
        Assert.Empty(vm.VisibleRows);
        Assert.Empty(vm.History);
        Assert.Null(vm.Selected);
        Assert.DoesNotContain("private", vm.LoginStatus);
        await vm.Enter();
        Assert.False(vm.SignedIn);
    }

    [Theory]
    [InlineData(false, 10)]
    [InlineData(true, 60)]
    public async Task RefreshCannotExtendSessionForever(bool active, int steps)
    {
        var clock = new TestClock();
        var vm = new Dashboard(new FakeCatalog(), clock);
        await vm.Enter();
        for (var i = 0; i < steps; i++)
        {
            Assert.True(vm.SignedIn);
            if (active) vm.RecordInput();
            clock.Ticks += TimeSpan.FromSeconds(30).Ticks;
            await vm.CheckSession();
        }
        Assert.False(vm.SignedIn);
        Assert.Empty(vm.VisibleRows);
    }

    [Fact]
    public async Task CatalogContractMatchesReadOnlyEndpoint()
    {
        Assert.Equal("https://catalog.example.com:8443/v1/me/certificates",
            CorporateCatalog.Endpoint("https://catalog.example.com:8443").AbsoluteUri);
        const string payload = """
            [{"holder":"Empresa de exemplo","type":"e-CNPJ A1","expires":"2028-04-10",
              "issuer":"AC Demo","serial":"FA01","issued":"2027-04-10"}]
            """;
        using var content = new StringContent(payload);
        var cert = Assert.Single(await CorporateCatalog.ReadCatalogAsync(content, default));
        Assert.Equal("Empresa de exemplo", cert.Holder);
        Assert.Equal("FA01", cert.Serial);
        Assert.Equal(new DateOnly(2028, 4, 10), cert.Expires);
        Assert.Equal(new DateOnly(2027, 4, 10), cert.Issued);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[null]")]
    [InlineData("[{}]")]
    [InlineData("""[{"holder":null,"type":"S/MIME","expires":"2028-04-10"}]""")]
    [InlineData("""[{"holder":"Exemplo","type":"S/MIME","expires":"2028-04-10","issued":"2027-04-10","issuer":"AC"}]""")]
    [InlineData("""[{"holder":"Exemplo","type":"S/MIME","expires":"2028-04-10","issued":"2028-04-10","issuer":"AC","serial":"AB"}]""")]
    public async Task InvalidCatalogIsRejectedBeforeFiltering(string payload)
    {
        using var content = new StringContent(payload);
        var error = await Record.ExceptionAsync(() => CorporateCatalog.ReadCatalogAsync(content, default));
        Assert.True(error is JsonException or InvalidDataException);
    }

    [Fact]
    public void DeadlineAndStatusUseTheSameReferenceDay()
    {
        var item = Item("Exemplo");
        var row = new Row(item, item.Expires.AddDays(-1));
        Assert.Equal(Validity.Expiring, row.Status);
        Assert.Equal("Vence amanhã", row.Deadline);
    }
}
