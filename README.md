# Cert Admin

Interface desktop do Cert Security, em .NET 10 e Avalonia. Abra `Cert_Security.sln` na raiz ou `admin/CertAdmin.csproj` diretamente. A compilação independe do checkout do backend.

## Executar a demonstração

Na raiz, com o SDK do .NET 10 instalado, execute

```sh
dotnet restore
dotnet test
dotnet run --project admin --configuration Debug -- --demo
```

Em **Entrar na demonstração**, abra a visão geral, selecione uma estação para conferir a instalação simulada ou um certificado para ver propriedades, autorizações e histórico. **Usuários** permite filtrar por conta, setor e acesso. **Simular acesso** mostra a consulta de um funcionário. O catálogo local inclui 16 usuários, 10 certificados e licenças fictícias.

As ações administrativas funcionam somente na memória da demonstração. Nenhuma gravação é enviada ao servidor. Não informe dados reais.

## Consulta corporativa

Sem o argumento de demonstração, o aplicativo faz uma consulta individual de metadados por HTTPS com certificado de cliente. A versão Release ignora `--demo`. Para compilar e iniciar o cliente, use `dotnet run --project admin -c Release`.

A TI deve provisionar a credencial de acesso e as variáveis descritas em [SECURITY.md](SECURITY.md). A API compatível é a do projeto CertificateAgent.Api, no repositório do agente. A rota é `GET /v1/me/certificates`. A resposta é uma lista JSON com holder, type, issuer, serial, issued e expires. As datas usam o formato AAAA-MM-DD. A autorização é verificada pelo servidor.

O cliente corporativo ainda não oferece login administrativo com MFA, operações de escrita, instalação de PFX ou execução em segundo plano.

## Organização

A solução tem dois projetos de aplicação. `admin/CertAdmin.csproj` referencia `core/CertSecurity.Core.csproj`. O Core é uma biblioteca sem dependência do Avalonia. Ele valida os metadados recebidos antes de entregá-los à interface.

O agente Windows e a API ficam no [repositório CertificateAgent](https://github.com/wellitondasilvadelima/CertificateAgent.). A integração atual usa somente a API HTTPS. Ainda não existe comunicação direta com o agente local. Para alterar a integração, mantenha o contrato em `core/Contracts` e a implementação em `core/Services`.

- `admin/Views` contém a janela, os diálogos e o gráfico de validade.
- `admin/ViewModels` contém navegação, sessão, propriedades, filtros e indicadores.
- `core/Contracts` define o formato local de leitura do catálogo.
- `core/Services` contém o cliente HTTPS e a seleção da credencial.
- `admin/Demo` concentra os dados fictícios e as regras da simulação.
- `tests/CertAdmin.Tests` verifica o contrato, a sessão e os fluxos da interface.
- `legacy/WinForms` preserva o projeto vazio original em .NET Framework 4.7.2, fora da solução ativa.

O console foi adaptado a partir do trabalho em CertificateAgent, revisão `baf093f`. A licença original consta em [LICENSE.txt](LICENSE.txt).
