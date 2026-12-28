using CertAdmin.Demo;
using CertSecurity.Core.Contracts;

namespace CertAdmin;

public sealed partial class Dashboard
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;
    private long lastInput;
    private long started;
    private long checkedAt;
    private bool verified;
    public bool Demo => catalog is DemoCatalog;
    public string SourceLabel => Demo ? "Catálogo simulado" : "Catálogo corporativo";
    public string WindowTitle => $"Cert Admin • {SourceLabel}";
    public string LoginTitle => Demo ? "Console de administração" : "Acesso ao catálogo";
    public string LoginButton => Demo ? "Entrar na demonstração" : "Consultar com certificado";
    public string LoginHelp => Demo
        ? "Use apenas dados fictícios. As alterações duram até fechar o aplicativo. Não há autenticação nem acesso ao repositório do computador."
        : "A consulta exige um certificado de acesso cadastrado pela TI para esta conta e estação. A sessão termina após cinco minutos de inatividade.";
    public string LoginStatus { get; private set; } = "";
    public bool CanCopy => Demo && Admin && HasSelection;

    public void RecordInput()
    {
        if (!SignedIn || Demo || ExpireIfNeeded()) return;
        lastInput = clock.GetTimestamp();
    }

    private bool ExpireIfNeeded()
    {
        if (clock.GetElapsedTime(lastInput) < TimeSpan.FromMinutes(5) &&
            clock.GetElapsedTime(started) < TimeSpan.FromMinutes(30) &&
            clock.GetElapsedTime(checkedAt) < TimeSpan.FromSeconds(45)) return false;
        EndProtectedSession("Sessão encerrada. Consulte novamente.");
        return true;
    }

    private void EndProtectedSession(string message)
    {
        Exit();
        LoginStatus = message;
        Refresh();
    }

    public async Task CheckSession()
    {
        if (Demo || !SignedIn || ExpireIfNeeded()) return;
        if (clock.GetElapsedTime(checkedAt) >= TimeSpan.FromSeconds(30))
            await Sync();
    }
}
