# Liberação do SistemaAdvocacia

## Revisão de 29/12/2026

A versão funcional permanece em homologação. A revisão partiu do commit 010e22bb966486b30b993d7933ee73e3fbd27830. A compilação Release passou sem avisos e sem erros. Foram reexecutadas as simulações de cobrança, recuperação de senha e fontes judiciais. Os testes com PostgreSQL, Chrome e dois escritórios constam da rodada anterior em [VALIDACAO.md](VALIDACAO.md). Não houve execução confirmada do GitHub Actions para o commit de partida.

A revisão posterior de 29/12 consta em VALIDACAO.md. Consulte README.md para as novas configurações.

## Ordem de liberação

1. **Infraestrutura.** Disponibilizar Docker e criar o arquivo privado de cada escritório a partir de .env.example. Definir domínio, credenciais e configuração HTTPS. Rodar a instalação isolada, conferir /health, sessão segura, reinicialização e restauração de uma cópia externa do backup.
2. **Escritório e segurança.** Substituir dados de demonstração, confirmar registros profissionais e revisar textos, retenção e privacidade. Validar permissões por processo, MFA, recuperação por e-mail, auditoria e tratamento de PDFs. Confirmar varredura real no ClamAV, concessão e revogação por processo, trilha de auditoria e resposta aos pedidos de privacidade.
3. **Judicial.** Homologar DataJud e DJEN com processos públicos autorizados e comparar os resultados com as fontes oficiais. Conferir sigilo, atrasos, repetições e limites de paginação. Ativar Escavador e Codilo apenas com acesso contratado e respostas validadas. A validação de prazos permanece com a equipe jurídica.
4. **Atendimento e IA.** Verificar com destinatários de teste a entrega SMTP, o segundo fator e WhatsApp com autorização e cancelamento. Homologar resumos em dados sintéticos antes de habilitar o envio de conteúdo ao provedor.
5. **Operação comercial.** Validar o checkout do Mercado Pago com contas de teste. Testar webhooks e conciliação com conta de homologação, configurar a central e conferir suspensão e reativação. Homologar o fluxo CMS com certificado real e cadeia de confiança do escritório. A confirmação de leitura é independente da assinatura.
6. **Aceite.** Executar novamente a suíte completa, testar dispositivos reais, acessibilidade, carga e recuperação de falhas. Registrar evidências e aprovação do escritório. A implantação pública ainda não foi realizada.

## Verificação sem publicar

Com Node 24, execute `node preflight.cjs aurora` para ler .env.aurora e consultar a disponibilidade local do Docker e do Compose. Substitua aurora pelo identificador do escritório. O verificador não imprime valores, não inicia contêineres e não consulta APIs externas. Recursos opcionais ausentes são informados, sem bloquear a configuração básica. A leitura considera o arquivo local, sem interpolação de variáveis do shell. Use `node preflight.cjs --test` para testar as regras com valores sintéticos.

Consulte [README.md](README.md) para implantação e [COMPARATIVO.md](COMPARATIVO.md) para as referências de mercado.
