using CertSecurity.Core.Contracts;

namespace CertAdmin.Demo;

public sealed class DemoCatalog : ICertificateCatalog
{
    internal AccessDirectory Directory { get; } = Seed();

    private static AccessDirectory Seed()
    {
        var start = DateOnly.FromDateTime(DateTime.Today);
        var data = new AccessDirectory();
        var marina = data.SavePerson(null, "Marina Costa", "marina@example.com", "Financeiro", "PC-FIN-01");
        var pedro = data.SavePerson(null, "Pedro Lima", "pedro@example.com", "Fiscal", "PC-FISCAL-02");
        var beatriz = data.SavePerson(null, "Beatriz Rocha", "beatriz@example.com", "Contabilidade", "PC-CONT-03");
        data.SavePerson(null, "Ana Ribeiro", "ana.ribeiro@example.com", "Fiscal", "PC-FISCAL-04");
        var rafael = data.SavePerson(null, "Rafael Souza", "rafael.souza@example.com", "Contabilidade", "PC-CONT-05");
        data.SavePerson(null, "Camila Mendes", "camila.mendes@example.com", "Departamento Pessoal", "PC-DP-06");
        data.SavePerson(null, "Bruno Santos", "bruno.santos@example.com", "Financeiro", "PC-FIN-07");
        data.SavePerson(null, "Juliana Ferreira", "juliana.ferreira@example.com", "Societário", "PC-SOC-08");
        data.SavePerson(null, "Lucas Oliveira", "lucas.oliveira@example.com", "Fiscal", "PC-FISCAL-09");
        var fernanda = data.SavePerson(null, "Fernanda Alves", "fernanda.alves@example.com", "Contabilidade", "PC-CONT-10");
        data.SavePerson(null, "Diego Martins", "diego.martins@example.com", "Departamento Pessoal", "PC-DP-11");
        data.SavePerson(null, "Patrícia Gomes", "patricia.gomes@example.com", "Atendimento", "PC-ATEND-12");
        data.SavePerson(null, "Gustavo Nunes", "gustavo.nunes@example.com", "Societário", "PC-SOC-13");
        var carla = data.SavePerson(null, "Carla Dias", "carla.dias@example.com", "TI", "PC-TI-14");
        var igor = data.SavePerson(null, "Igor Barros", "igor.barros@example.com", "TI", "PC-TI-15");
        var nina = data.SavePerson(null, "Nina Campos", "nina.campos@example.com", "TI", "PC-TI-16");
        foreach (var cert in Samples(start)) data.SaveCertificate(null, cert);
        var closing = data.SaveGrant(null, beatriz.Id, data.Certificates[0].Id, start.AddDays(7), "Fechamento mensal");
        var personal = data.SaveGrant(null, marina.Id, data.Certificates[1].Id, start.AddDays(45), "Rotinas financeiras");
        data.RecordInstallation(closing.Id, closing.Computer, DateTimeOffset.Now);
        data.RecordInstallation(personal.Id, personal.Computer, DateTimeOffset.Now);
        data.SaveGrant(null, pedro.Id, data.Certificates[2].Id, start.AddDays(90), "Declarações trimestrais");
        void AddSample(string holder, string type, string serial, string issuer, int days,
            Person? user, string purpose, bool installed)
        {
            var end = start.AddDays(days);
            var entry = data.SaveCertificate(null, new Certificate(holder, type, end)
            {
                Serial = serial, Issuer = issuer, Issued = end.AddYears(-1)
            });
            if (user == null) return;
            var grant = data.SaveGrant(null, user.Id, entry.Id, start.AddDays(Math.Min(90, days)), purpose);
            if (installed) data.RecordInstallation(grant.Id, grant.Computer, DateTimeOffset.Now);
        }

        const string accounting = "AC Contabilidade Demo";
        const string it = "AC TI Interna Demo";
        AddSample("Rafael Souza", "e-CPF A1", "CA01 160A 1001", accounting, 168,
            rafael, "Assinatura de demonstrações contábeis", true);
        AddSample("Cedro Indústria", "e-CNPJ A1", "CA02 160A 1002", accounting, 18,
            fernanda, "Escrituração contábil do cliente", true);
        AddSample("Vale Sul Serviços", "e-CNPJ A1", "CA03 160A 1003", accounting, 235,
            null, "", false);
        AddSample("Carla Dias", "Cliente TLS", "7101 B001 1014", it, 145,
            carla, "Autenticação no portal de suporte", true);
        AddSample("Igor Barros", "Cliente TLS", "7102 B002 1015", it, 26,
            igor, "Autenticação na central de infraestrutura", false);
        AddSample("Nina Campos", "S/MIME", "7103 B003 1016", it, 312,
            nina, "Assinatura de e-mails da equipe de TI", false);

        var office = data.SavePlan(null, "Escritório Pro", "Norte Sistemas", 5, start.AddDays(126));
        var fiscal = data.SavePlan(null, "Fiscal Desktop", "Exemplo Tecnologia", 1, start.AddDays(18));
        data.SavePlan(null, "Gestão de contratos", "Norte Sistemas", 3, start.AddDays(-3));
        data.SetSeat(office.Id, marina.Id, true);
        data.SetSeat(office.Id, pedro.Id, true);
        data.SetSeat(fiscal.Id, pedro.Id, true);
        return data;
    }

    public async Task<IReadOnlyList<Certificate>> ListMineAsync(CancellationToken cancellation)
    {
        await Task.Delay(400, cancellation);
        return Directory.Certificates.Select(x => x.Data).ToArray();
    }

    private static Certificate[] Samples(DateOnly start) =>
        [
            new("Aurora Logística", "e-CNPJ A1", start.AddDays(9))
            {
                Issued = start.AddDays(9).AddYears(-1), Serial = "7A91 4D06 2FA3", Issuer = "AC Exemplo A1"
            },
            new("Marina Costa", "e-CPF A1", start.AddDays(124))
            {
                Issued = start.AddDays(124).AddYears(-1), Serial = "9C16 812E 49AB", Issuer = "AC Exemplo A1"
            },
            new("Horizonte Engenharia", "e-CNPJ A1", start.AddDays(201))
            {
                Issued = start.AddDays(201).AddYears(-1), Serial = "E508 4B2D 9003", Issuer = "AC Exemplo A1"
            },
            new("Vértice Comércio", "e-CNPJ A1", start.AddDays(-7))
            {
                Issued = start.AddDays(-7).AddYears(-1), Serial = "55AF 0689 4CDC", Issuer = "AC Exemplo A1"
            }
        ];
}
