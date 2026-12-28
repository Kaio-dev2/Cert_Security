# Limites do cliente Cert Admin

Esta versão é um piloto. A administração local de demonstração é iniciada somente com a compilação Debug e o argumento único `--demo`. Ela não serve como autenticação e não altera os registros do backend.

## Configuração corporativa de teste

- `CERTAGENT_ORIGIN` deve conter somente a origem HTTPS da API, por exemplo `https://catalogo.example.com:8443`.
- `CERTAGENT_CLIENT_SHA256` identifica o certificado de acesso da estação por 64 caracteres hexadecimais sem separadores. Não é a senha nem a chave privada.
- A conta do usuário precisa de uma credencial corporativa dedicada em `CurrentUser/My`, com chave privada, uso de assinatura digital e finalidade de autenticação de cliente. O servidor deve aceitar essa credencial e a estação precisa confiar na cadeia do servidor.
- Restrinja a configuração e a distribuição do executável à TI. Não inclua PFX de clientes, senhas, planilhas confidenciais ou a política do servidor neste repositório.

O cliente mantém a consulta em memória, recusa redirecionamentos, tenta revalidar a cada 30 segundos e encerra a sessão em caso de falha. A sessão expira após cinco minutos sem interação ou trinta minutos no total. Essas medidas não substituem a autenticação individual, as políticas de bloqueio do sistema operacional nem a auditoria do servidor.

Antes de produção, valide o provisionamento, a revogação, o acesso administrativo e a integração no Windows. O serviço de agente e a API são distribuídos separadamente. Não configure segredos do backend no cliente.
