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
