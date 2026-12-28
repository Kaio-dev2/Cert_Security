using CertAdmin.Demo;
using CertSecurity.Core.Contracts;
using CertAdmin;
using Xunit;

public class AccessTests
{
    private readonly AccessDirectory data = new();
    private readonly DateOnly today = DateOnly.FromDateTime(DateTime.Today);
    private readonly Person person;
    private readonly Entry entry;
    public AccessTests()
    {
        person = data.SavePerson(null, "Ana", "ana@example.com", "Fiscal");
        entry = data.SaveCertificate(null, new("Exemplo", "e-CNPJ A1", today.AddDays(10))
        { Issued = today.AddDays(-5), Serial = "AA12", Issuer = "AC" });
    }
    private Grant Grant(int days = 3) =>
        data.SaveGrant(null, person.Id, entry.Id, today.AddDays(days), "Fechamento");

    [Fact]
    public void UnlinkedRecordsCanBeEditedAndDeleted()
    {
        data.SavePerson(person.Id, "Ana Silva", person.Email, "Financeiro");
        data.SaveCertificate(entry.Id, entry.Data with { Holder = "Empresa" });
        Assert.Equal("Ana Silva", data.People.Single().Name);
        Assert.Equal("Empresa", data.Certificates.Single().Data.Holder);
        data.DeletePerson(person.Id);
        data.DeleteCertificate(entry.Id);
        Assert.Empty(data.People);
        Assert.Empty(data.Certificates);
        Assert.Equal(6, data.Changes.Count);
    }

    [Fact]
    public void DuplicateIdentifiersRejected()
    {
        Assert.Throws<InvalidOperationException>(() => data.SavePerson(null, "C", "ANA@example.com", "RH"));
        Assert.Throws<InvalidOperationException>(() => data.SaveCertificate(null, entry.Data with { Serial = "aa 12" }));
    }

    [Fact]
    public void GrantHasInclusiveEndAndCannotOutliveCertificate()
    {
        Assert.Throws<InvalidOperationException>(() => Grant(11));
        Assert.Throws<InvalidOperationException>(() => Grant(-1));
        var grant = Grant();
        Assert.Throws<InvalidOperationException>(() => Grant());
        Assert.Single(data.ForPerson(person.Id, today.AddDays(3)));
        Assert.Empty(data.ForPerson(person.Id, today.AddDays(4)));
        data.SaveGrant(grant.Id, person.Id, entry.Id, today.AddDays(8), "Prorrogação");
        Assert.Single(data.ForPerson(person.Id, today.AddDays(4)));
        Assert.Empty(data.ForPerson(999, today));
    }

    [Fact]
    public void BlockDoesNotRestoreGrantsAfterUnblock()
    {
        var grant = Grant();
        data.TogglePerson(person.Id);
        Assert.Throws<InvalidOperationException>(() => Grant());
        data.TogglePerson(person.Id);
        Assert.Empty(data.ForPerson(person.Id, today));
        Assert.Throws<InvalidOperationException>(() => data.SaveGrant(grant.Id, person.Id, entry.Id, today, "Teste"));
        Grant();
        Assert.Single(data.ForPerson(person.Id, today));
    }

    [Fact]
    public void RevocationKeepsHistoryAndLinkedIdentifiers()
    {
        var grant = Grant();
        Assert.Throws<InvalidOperationException>(() => data.Revoke(grant.Id, ""));
        data.Revoke(grant.Id, "Fim do contrato");
        Assert.Contains("Fim do contrato", data.Changes.First().Target);
        Assert.Empty(data.ForPerson(person.Id, today));
        Assert.Throws<InvalidOperationException>(() => data.DeleteCertificate(entry.Id));
        Assert.Throws<InvalidOperationException>(() => data.DeletePerson(person.Id));
        Assert.Throws<InvalidOperationException>(() => data.SaveCertificate(entry.Id, entry.Data with { Serial = "AC123" }));
        Assert.Throws<InvalidOperationException>(() => data.SavePerson(person.Id, "B", "b@example.com", "RH"));
    }

    [Fact]
    public async Task LinksAndPreviewOnlyShowSelectedAccount()
    {
        var vm = new Dashboard(new DemoCatalog());
        await vm.Enter();
        vm.FromCertificate();
        Assert.Equal("Beatriz Rocha", Assert.Single(vm.Lines).Name);
        vm.Page = 4;
        vm.SelectedLine = vm.Lines.First();
        vm.FromUser();
        Assert.All(vm.Lines, l => Assert.Equal("Marina Costa", l.Name));
        vm.Page = 4;
        vm.SelectedLine = vm.Lines.First();
        await vm.PreviewUser();
        Assert.False(vm.Admin);
        Assert.Equal("Marina Costa", Assert.Single(vm.VisibleRows).Item.Holder);
        Assert.DoesNotContain(vm.VisibleRows, r => r.Item.Holder.Contains("Horizonte"));
        vm.Page = 5;
        Assert.True(vm.Overview);
        Assert.Empty(vm.Lines);
        vm.Exit();
        Assert.Empty(vm.VisibleRows);
    }

    [Fact]
    public void BulkRevocationAffectsOnlyOneCertificateAndRequiresReason()
    {
        Grant();
        var other = data.SavePerson(null, "Bia", "bia@example.com", "RH");
        var second = data.SaveCertificate(null, entry.Data with { Serial = "12AF" });
        data.SaveGrant(null, other.Id, entry.Id, today, "Teste");
        data.SaveGrant(null, other.Id, second.Id, today, "Teste");
        Assert.Throws<InvalidOperationException>(() => data.RevokeAll(entry.Id, " "));
        Assert.Equal(2, data.ActiveCount(entry.Id));
        data.RevokeAll(entry.Id, "Incidente");
        Assert.Equal(0, data.ActiveCount(entry.Id));
        Assert.Equal(second.Data, Assert.Single(data.ForPerson(other.Id, today)));
        Assert.Equal(2, data.Changes.Count(c => c.Target.Contains("Incidente")));
    }
}
