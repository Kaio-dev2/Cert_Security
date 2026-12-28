namespace CertAdmin.Demo;

public sealed partial class AccessDirectory
{
    // A grant alone never counts as evidence of installation.
    private readonly Dictionary<int, DateTimeOffset> reports = [];
    public DateTimeOffset? LastReport(int grantId) =>
        reports.TryGetValue(grantId, out var time) ? time : null;

    public void RecordInstallation(int grantId, string computer, DateTimeOffset time)
    {
        var grant = grants.Single(g => g.Id == grantId);
        Check(Status(grant, Today) == "Ativa" && grant.Computer.Length > 0 &&
            grant.Computer == computer && User(grant.PersonId).Computer == computer,
            "O computador não corresponde à autorização vigente.");
        Check(time <= DateTimeOffset.Now && (LastReport(grantId) == null || time >= LastReport(grantId)),
            "Horário de confirmação inválido.");
        reports[grantId] = time;
    }
}
