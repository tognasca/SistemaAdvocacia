# Aurora · Advocacia

Versão de demonstração e homologação. A marca, o processo e as pessoas da demonstração são fictícios. Não use dados reais nem exponha o modo Development.

## Início rápido

Com .NET SDK 10, execute `pwsh -File Demo.ps1` na pasta do projeto e abra http://127.0.0.1:5274. Na primeira execução, o SDK precisa restaurar as dependências. Para trabalhar com o cache do Windows, use `dotnet restore --source "$HOME/.nuget/packages" -p:NuGetAudit=false` e depois `dotnet run --no-restore --no-launch-profile` com ASPNETCORE_ENVIRONMENT=Development e ASPNETCORE_URLS=http://127.0.0.1:5274.

| Perfil | Usuário | Senha de demonstração |
|---|---|---|
| Gestão | admin | Aurora!Demo2027 |
| Cliente | cliente@demo.test | Cliente!Demo2027 |

O modo local grava dados em data/demo.json. Os cookies expiram ao reiniciar. A consulta periódica fica desligada neste modo. Para testar com PostgreSQL, defina DB com uma conexão Npgsql para uma base de testes vazia e use dotnet run com Development em vez de Demo.ps1. A migração é aplicada na inicialização. Dados de demonstração só são criados em Development e para escritório sem registros.

## Roteiro de apresentação

1. Solicite atendimento na página inicial. O horário é uma preferência. A solicitação aparece em Contato, onde o escritório altera a situação e registra a reunião em Agenda.
2. Entre como admin em Área do cliente. Em Site, configure nome, apresentação, WhatsApp com DDI e o tema. Em Artigos, salve e depois publique.
3. Cadastre um cliente com e-mail e senha de pelo menos 12 caracteres. Cadastre o processo com número CNJ válido e tribunal. Abra o processo para inserir notas internas, prazos, publicações, documentos, mensagens ou movimentações.
4. Verifique a movimentação antes de mudar sua situação para Publicado. A edição retira o conteúdo do portal até nova revisão. Prazos, notas e publicações são internos. Documentos, mensagens e agenda são compartilhados imediatamente com o cliente vinculado.
5. Saia e entre com o cliente. Confira o histórico, a agenda e o envio de PDF. Os anexos ficam no banco e o download exige sessão e autorização.
6. Para validar a separação de escritórios, execute uma instância por escritório com OFFICE e chaves de proteção distintos. Não reutilize uma base de demonstração em produção.

## Infraestrutura

ASP.NET Core 10, EF Core, PostgreSQL, HTML, CSS e JavaScript sem etapa de build do frontend. Os endpoints aceitam formulários multipart com X-Portal igual a 1 nas operações POST. GET /state retorna a visão autorizada, GET /file/{id} entrega um PDF, GET /health testa a conexão. POST /login, /logout e /save tratam autenticação e operações. A tabela Items usa escopo por escritório e chave única por tipo.

Para homologação com Docker Compose, forneça PG_PASSWORD alfanumérica aleatória e ADMIN_PASSWORD forte de pelo menos 12 caracteres pelo gerenciador de segredos do ambiente. Configure OFFICE e, opcionalmente, DATAJUD_KEY. Execute `docker compose up -d --build`. A origem escuta em 127.0.0.1:5280. Configure um proxy HTTPS com domínio exclusivo antes de testar login fora de Development. Cookies de produção exigem HTTPS. O compose não inclui um túnel ativo.

O monitor consulta processos ativos em PostgreSQL. SYNC_MINUTES aceita 0 (manual), 30, 60, 360, 720 ou 1440. O padrão é 360. Use apenas dados públicos e verifique a cobertura no tribunal. Não use a consulta para calcular prazos. A implementação DataJud é experimental e carece de validação com o serviço real. Não cadastre processos sigilosos para consulta externa.

## Testes

Com Node 24 e Chrome, instale Playwright 1.58.2 e execute `node test.cjs` contra uma instância de demonstração isolada. BASE define a URL e PLAYWRIGHT permite indicar o caminho do módulo local. O teste cria dados sintéticos. A automação do GitHub está em .github/workflows/check.yml.

## Limites antes de produção

- Completar arquitetura Next.js/TypeScript, Identity, permissões por profissional, MFA, recuperação e revogação de acesso, retenção de dados, varredura de anexos e auditoria de segurança. A versão atual usa autenticação por cookie e PasswordHasher do Identity.
- Completar equipe, páginas por área, SEO, consentimentos e textos reais com revisão jurídica e de privacidade. Confirmar identificação e registro profissional antes da publicação.
- Expandir agendamento, CRM, notificações, gestão de documentos, gestão financeira e assinaturas SaaS. Não há contratação, cobrança ou disparos automáticos.
- Homologar DataJud e implementar demais provedores autorizados, captura de intimações, webhooks, fila transacional, monitoramento de custos e resumos por IA. O WhatsApp funciona por link após configurar o número.
- Validar Docker, restauração de backup, HTTPS, domínio, Cloudflare, proteção de chaves, acessibilidade e desempenho em ambiente de homologação. O repositório é local.
