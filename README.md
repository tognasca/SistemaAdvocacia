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

## Operação por escritório

Cada implantação usa projeto Compose, porta, banco, chaves de sessão e arquivo de configuração independentes. Copie .env.example para .env.aurora, defina OFFICE=aurora, uma WEB_PORT exclusiva e credenciais próprias. Use uma máquina com Docker Compose e execute `pwsh -File deploy.ps1 -Office aurora`. Para habilitar o túnel, configure um token exclusivo, crie a rota para http://web:8080 no painel Cloudflare e acrescente -Tunnel ao comando. Confirme o domínio HTTPS, o login, o cookie de sessão e o isolamento antes de liberar acesso. Não reutilize credenciais ou nomes de volume entre escritórios. O script usa um projeto chamado adv-aurora. Não misture com instalações anteriores iniciadas sem nome de projeto.

### Recuperação

O perfil backup executa pg_dump ao iniciar e a cada 24 horas. A validação do catálogo pelo pg_restore não equivale a um teste de restauração. Os arquivos ficam no volume backups por aproximadamente 30 dias. Mantenha cópias externas cifradas e proteja o volume keys. Para ensaiar restauração, copie um dump para um ambiente isolado e restaure em um banco vazio com pg_restore --exit-on-error --no-owner -d banco_teste arquivo.dump. Compare contagens e execute os testes antes de qualquer troca de origem. Nunca use o banco de produção na suíte.

### Atendimento e gestão

- Contato permite confirmar a reunião para um cliente de mesmo e-mail. Uma data solicitada não garante reserva. A agenda bloqueia horários iniciais iguais.
- Cadastre profissionais em Equipe e publique os perfis autorizados. Em Clientes, Bloqueado encerra o acesso nas requisições seguintes. O cliente altera a senha pelo portal.
- Financeiro registra cobranças em reais. Os pagamentos são lançamentos manuais em centavos. Recebimentos parciais atualizam o saldo e o painel destaca valores atrasados. Não há movimentação bancária. Assinatura registra o plano contratado. O checkout opcional do Mercado Pago é descrito abaixo.
- Contratos começam em rascunho. Ao compartilhar, o cliente pode registrar leitura. Não há assinatura digital.
- Na aba Integrações, o indicador de configuração não testa a resposta da API. A agenda do monitor é definida por SYNC_MINUTES. A opção DJEN fica desligada até ser ativada. Consultas de processos sigilosos são bloqueadas. A sincronização não substitui conferência oficial. Consultas externas podem ter custo.
- DataJud usa DATAJUD_KEY. A consulta DJEN solicita até dez páginas de cem registros por consulta e registra o limite em Auditoria quando há indicação de mais resultados. Escavador usa ESCAVADOR_KEY e a rota de movimentações por CNJ. Codilo requer CODILO_KEY e uma URL HTTPS contratada com marcador {cnj} e resposta normalizada em lista ou items, contendo id, texto, data e tipo. Confirme os contratos e a paginação antes de operar. As fontes comerciais são manuais.
- Para resumos, defina OPENAI_API_KEY, OPENAI_MODEL e AI_ENABLED=true apenas após autorização de tratamento. O envio é manual por registro, com confirmação. O resultado vai para Interno. Revise antes de comunicar. Não há definição automática de prazos.
- E-mails requerem SMTP_HOST, SMTP_PORT, SMTP_USER, SMTP_PASSWORD e SMTP_FROM. Para o segundo fator, valide o envio e configure ADMIN_EMAIL antes de ativar EMAIL_MFA=true. Códigos expiram em cinco minutos. Use uma réplica por escritório, pois os desafios ficam na memória do processo.
- WhatsApp requer WA_PHONE_ID, WA_TOKEN, WA_VERSION e WA_TEMPLATE aprovado em pt_BR sem parâmetros. O cliente autoriza ou cancela em Avisos. O trabalhador consulta o consentimento antes de enviar. A fila exige PostgreSQL e uma única réplica. A situação Enviado significa aceitação pelo provedor, sem confirmação de entrega. Verifique falhas em Envios e reenvie se necessário. Não inclua informações processuais no modelo.
- Dados de acesso ficam no ambiente do servidor. Não cole segredos em tickets, arquivos versionados ou no navegador.

## Rotina da equipe

Colaboradores é a área de contas internas e Equipe contém os perfis públicos. Cada endereço de e-mail pode ter um único papel por escritório. A gestão enxerga todos os registros. O colaborador recebe as próprias tarefas, seus apontamentos, o conteúdo público e os PDFs de processos com permissão expressa e vigente. O cliente não recebe despesas, tarefas, horas ou prazos internos. Ao bloquear um membro, reatribua antes as pendências.

Em Publicações ou Movimentos, escolha Criar prazo para registrar uma providência em revisão. Valide a data com o advogado e crie a tarefa vinculada. O quadro aceita filtros por período, responsável e texto. Os horários das tarefas seguem Brasília. Concluir uma tarefa não baixa o prazo judicial. Somente a gestão encerra e reabre tarefas. O registro de horas é manual e não gera cobrança automática.

Em Despesas, registre o valor e o vencimento, com vínculo opcional a um processo. A baixa pode indicar pagamento ou cancelamento. O saldo considera pagamentos de clientes menos despesas pagas. Os relatórios de cada módulo podem ser filtrados e exportados em CSV. O filtro de despesas usa vencimento, não a data da baixa.

Com SMTP_HOST e SMTP_FROM configurados, a tela de entrada oferece recuperação para clientes e colaboradores. O código é de uso único e expira em dez minutos. Após cinco erros, solicite outro código. A senha do administrador permanece no ambiente. Desafios de acesso e recuperação são locais ao processo. Use apenas uma réplica por escritório.

## Assinatura mensal

Configure MP_ACCESS_TOKEN e MP_BACK_URL (HTTPS) somente no ambiente do servidor. Teste primeiro com contas do ambiente de testes. Cadastre o plano e o valor mensal em reais, confirme a solicitação e encaminhe o pagador ao checkout. O título do plano e o e-mail do pagador são enviados ao Mercado Pago. Não use dados de processos no título. A data do plano local é administrativa. O calendário de cobranças é definido pelo provedor após a adesão.

A situação administrativa local é distinta da autorização do provedor. Consulte manualmente em Assinatura. Uma autorização não é comprovante de recebimento. Se uma chamada falhar, confira primeiro o painel externo e concilie pelo ID da assinatura. O sistema bloqueia novas criações para aquele plano enquanto houver um vínculo. Suspensão, cancelamento e troca de plano devem ser tratados no provedor. Consulte Parcelas para acompanhar o processamento automático descrito abaixo.

## Testes adicionais

Execute `dotnet bin/Release/net10.0/Advocacia.dll --test-judicial`, `dotnet bin/Release/net10.0/Advocacia.dll --test-billing` e `dotnet bin/Release/net10.0/Advocacia.dll --test-recovery` para simulações locais sem tráfego externo. Para testar isolamento, após test.cjs, execute `node isolation.cjs` na mesma sessão Development com a variável DB apontando para um banco descartável. O script inicia uma segunda instância na porta 5398 e grava dados sintéticos.

## Operação e segurança · 29/12

### Central SaaS

Ative apenas na instância de gestão. Configure CENTRAL_PASSWORD exclusiva com pelo menos 16 caracteres, CENTRAL_EMAIL e EMAIL_MFA=true com SMTP operacional. Acesse como central. A instância local aparece automaticamente. Para incluir outras bases provisionadas, configure CENTRAL_OFFICES como objeto JSON. As chaves são identificadores de escritório e os valores são strings de conexão Npgsql mantidas no servidor. Use o valor shared apenas para escritórios que realmente compartilham a base. Não use URLs ou credenciais enviadas pelo navegador. Proteja a configuração fora do Git e limite os privilégios das contas do banco.

A central exibe contagens, plano, valor e situação. O vínculo com o gateway impede alterações locais do plano. Suspender a licença bloqueia o acesso aos dados do escritório, inclusive pelo administrador, preservando o site público. A reativação é manual. Isso não cancela assinaturas, notificações nem monitoramento. Instâncias novas precisam de provisionamento e migração antes do cadastro na central.

### Permissões e privacidade

Em Processos, a gestão libera leitura de PDFs a um colaborador ativo por 1 a 30 dias. A permissão cobre documentos vinculados ao processo durante o período, inclusive novos anexos. Em Permissões é possível revogá-la. Bloqueio de conta ou mudança para sigiloso revoga o vínculo. Downloads são auditados. Cópias já baixadas permanecem fora do controle do portal.

O cliente pode solicitar acesso, correção, exclusão ou revogação e exportar seus registros visíveis em JSON. A gestão acompanha os protocolos em Privacidade. O escritório deve analisar o pedido, executar as medidas cabíveis e responder. A troca de situação não apaga dados nem comprova conformidade legal.

### Contratos e arquivos

O Compose inclui ClamAV na rede interna. Em produção, configure CLAM_HOST e CLAM_PORT se usar infraestrutura própria. Os PDFs são verificados ao enviar e baixar. O envio de assinatura também passa pelo antivírus. Falha de comunicação ou detecção impede a operação. Em Development sem CLAM_HOST, a leitura e o envio de teste dispensam o scanner. Antes de usar dados reais, confirme a atualização das definições e a conectividade.

A gestão verifica a identidade do titular por canal independente e vincula a impressão SHA-256 do certificado ao contrato. O cliente baixa o original TXT e assina os bytes exatos no assinador externo, sem alterar codificação nem quebras de linha. O portal recebe apenas a assinatura destacada CMS em .p7s com o certificado. Não envie senha, chave privada ou arquivo .pfx. São conferidos certificado vinculado, integridade, algoritmo de resumo, uso de chave, cadeia confiável e revogação online. Configure as raízes confiáveis no servidor e inclua os intermediários na assinatura. Sem validação, o contrato não passa para Assinado. O fluxo não fornece carimbo do tempo, verificação jurídica da identidade ou certificação independente de conformidade ICP-Brasil.

### Parcelas

Configure MP_WEBHOOK_SECRET exclusivo e o endpoint HTTPS /hooks/mercadopago. O sistema valida o cabeçalho de assinatura, data.id, x-request-id e a janela de cinco minutos. Mantenha o relógio sincronizado. Eventos repetidos com o mesmo identificador são ignorados. O corpo recebido não determina valores ou autorização. O worker em PostgreSQL consulta a assinatura vinculada e as parcelas no Mercado Pago na próxima rodada de 30 segundos e também a cada 15 minutos. São aceitas até 100 páginas de 15 parcelas por ciclo. Conflitos são reprocessados. Divergências, recusas e estornos aparecem em Parcelas. Não há emissão de pagamentos nem baixa de honorários de clientes nesse fluxo.

Teste local adicional com `dotnet bin/Release/net10.0/Advocacia.dll --test-release`. As verificações usam dados efêmeros e simulados.

## Antes da comercialização

Consulte VALIDACAO.md. A implementação mantém ASP.NET Core, EF Core e frontend em JavaScript. O frontend continua em JavaScript. Os acessos temporários são por processo. Os planos são administrados por escritório. A conciliação cobre as parcelas da assinatura no provedor, sem importar extratos bancários. Não publique dados reais antes de revisão técnica e jurídica.
