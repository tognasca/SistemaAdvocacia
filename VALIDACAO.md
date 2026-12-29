# Validação de 23/12/2026

| Verificação | Resultado |
|---|---|
| Build Release .NET 10 | Passou, zero erros e avisos |
| Migração EF Core em PostgreSQL 18 isolado | Aplicada |
| Cadastro de contato e bloqueio de criação anônima de clientes | Passou |
| Login de gestão e clientes, CNJ inválido e duplicado | Passou |
| Nota interna, revisão, publicação e nova revisão após edição | Passou |
| Agenda e rejeição de horário duplicado | Passou |
| PDF, download autorizado e bloqueio para outro cliente | Passou |
| Chrome com Playwright, 390 e 1366 px | Home, acesso administrativo e lista de processos sem transbordamento horizontal |
| Modo local em JSON | Suíte anterior às extensões de edição, ficha interna e agenda passou |
| Isolamento entre dois escritórios, carga e acessibilidade | Não validados |
| Docker, Cloudflare, APIs externas e operação real | Não homologados |

A validação usa dados sintéticos e não comprova adequação jurídica ou segurança em produção.

## Evolução validada em 23/12/2026

- PostgreSQL 18 e Chrome via Playwright. Verificados os fluxos anteriores e a abertura de Financeiro, Contratos, Integrações e Equipe nas larguras de 390 e 1366 px.
- Testados pagamento parcial, rejeição de excesso, quitação, contrato oculto antes do compartilhamento, registro de leitura e negação a outro cliente.
- Verificados bloqueio com invalidação de sessão, troca de senha e rejeição da senha antiga, consentimento e cancelamento do WhatsApp, bloqueio de monitoramento por cliente e IA desativada.
- Backup manual pg_dump e restauração pg_restore em outra base. A contagem da tabela Items coincidiu nas duas bases com 96 registros sintéticos. Não houve comparação byte a byte.
- Build Release final sem avisos ou erros. As últimas alterações de inicialização e a sonda do contêiner foram compiladas após a suíte. Docker Compose config passou para os perfis backup e tunnel. Acesso ao daemon Docker negado.
- Não homologados com serviços reais: DataJud, DJEN, Escavador, Codilo, OpenAI, envio por SMTP, segundo fator por e-mail, WhatsApp, túnel, backup agendado e implantação. Não foram feitos envios a clientes.

## Rodada de gestão de trabalho e comparação de mercado

| Área | Evidência local |
|---|---|
| PostgreSQL e migração | Base de testes anterior atualizada com campos de atividade, versão, prioridade, duração e baixa. Build Release sem erros e sem avisos. |
| Processos | Movimentação convertida em prazo pendente de revisão e tarefa ligada ao processo. Tentativa duplicada rejeitada. |
| Equipe | Foram testados acesso restrito, bloqueio com tarefa aberta, edição concorrente desatualizada, restrição de conclusão, lançamento de horas e revogação de sessão. |
| Financeiro | Lançamento de despesas, baixa, rejeição de segunda baixa e ausência de acesso do cliente. |
| Navegador | Chrome via Playwright a 390 e 1366 px. Cadastro e busca de tarefa, abertura dos módulos e download CSV de horas com verificação do conteúdo. |
| Dois escritórios | Instâncias simultâneas na mesma base de teste. Verificados e-mails iguais em escritórios distintos, isolamento de registros, recusa de sessão do outro escritório, tentativa de alteração e download de documento. |
| Mercado Pago | Respostas simuladas para checkout pendente, autorização e rejeição de valor divergente. Nenhuma contratação, cobrança ou conciliação bancária real. |
| Recuperação de senha | Entrega simulada. Testados uso único do código, limite de tentativas e revogação. O envio por SMTP não foi homologado. |
| Fontes judiciais | Respostas sintéticas de DataJud, DJEN, Escavador e formato normalizado de Codilo. Verificados paginação DJEN, CNJ divergente, conferência antes de publicar, duplicidade e sigilo. |

O comparativo está em COMPARATIVO.md. Esta rodada não certifica segurança em produção, qualidade dos cadastros reais, cobertura dos tribunais ou conformidade jurídica. Docker Compose config passou. O daemon não permitiu iniciar contêineres. A execução com serviços externos ainda depende de homologação e de credenciais configuradas no servidor.

## 29/12/2026 · Central, contratos, permissões e conciliação

- Release .NET 10 compilado sem erros ou avisos. Verificador de configuração passou no cenário básico e nos nove cenários inválidos.
- Ambiente local com PostgreSQL 18. Testes de autenticação, revisão, sigilo de registros internos, deduplicação, contrato original, rejeição de arquivo de assinatura inválido, controle de documentos por processo, revogação, solicitações de privacidade, financeiro e tarefas passaram.
- Chrome via Playwright em 390 e 1366 px. Navegação, criação e filtro de tarefa, download de CSV e largura das telas testadas passaram.
- Duas instâncias de teste na mesma base. Alteração e conflito de versão do plano, suspensão e reativação, acesso à central, isolamento de registros, PDF e sessão testados.
- Testes locais com certificado efêmero e raiz própria exclusiva do teste. Verificadas aceitação da assinatura correta, rejeição de conteúdo alterado e de certificado divergente. Testado bloqueio sem scanner fora do ambiente de desenvolvimento.
- Dados simulados para validação de autenticação de webhook, repetição de parcela, estorno, divergência de valor, checkout, recuperação de senha e provedores judiciais. Sem cobrança ou comunicação externa.

O acesso ao Docker Desktop foi negado na sessão. O teste de Compose foi adicionado ao workflow e exige confirmação no GitHub. Continuam sem homologação a atualização real do ClamAV, a cadeia e a consulta de revogação do certificado de produção, as credenciais, os webhooks reais e a publicação HTTPS no domínio definitivo. Os testes não constituem auditoria independente nem certificação jurídica.
