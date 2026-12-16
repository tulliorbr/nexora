# PRIV-001 — Inventário de dados pessoais e retenções

| Campo | Valor |
|---|---|
| ID | PRIV-001 |
| Status | Em revisão |
| Release / Milestone | R1 / M10 (documento vivo desde M1) |
| Dependências | 05-data-model, AUTH-*, MEM-*, AUD-*, BIL-*, OBS-003 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Manter um mapa verificável de quais dados pessoais existem, onde, para quê, por quanto tempo e como são removidos.

## 2. Contexto e escopo
- **Dentro:** inventário por campo/tabela, finalidade, base legal preliminar, retenção, mecanismo de expurgo, inclusão na exportação; verificação automatizada de que colunas novas com dados pessoais estão inventariadas.
- **Fora:** RIPD/DPIA formal, registro de operações para autoridade, contratos (atividades jurídicas, não técnicas).

## 3. Atores
Equipe de desenvolvimento (mantém), revisor de PR (verifica), titular (beneficiário indireto).

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| PRIV-001.FR-01 | Manter a tabela de inventário (§5) como fonte de verdade, atualizada no mesmo PR de qualquer mudança de schema que envolva dado pessoal. | MUST |
| PRIV-001.FR-02 | Colunas com dado pessoal são marcadas no modelo EF (anotação/convention `[PersonalData]` ou equivalente) com categoria e retenção. | MUST |
| PRIV-001.FR-03 | Teste automatizado compara as colunas marcadas no modelo com um arquivo de inventário legível por máquina (`specs/16-privacy-lgpd/inventory.yaml`, criado na Fase F); divergência falha o CI. | MUST |
| PRIV-001.FR-04 | Cada retenção listada tem um job implementado e testado (referência na coluna "Mecanismo"). | MUST |
| PRIV-001.FR-05 | Campos marcados como pessoais são automaticamente incluídos na exportação (PRIV-002) quando pertencem ao titular. | SHOULD |

## 5. Inventário (R1)

| Dado | Local | Titular | Finalidade | Base legal (preliminar) | Retenção | Mecanismo | Exportado |
|---|---|---|---|---|---|---|---|
| Nome de exibição | `identity.users.display_name` | Usuário | Identificação na plataforma | Execução de contrato | Vida da conta | PRIV-003 | Sim |
| E-mail | `identity.users.email`, `email_normalized` | Usuário | Login, comunicação do serviço | Execução de contrato | Vida da conta | PRIV-003 | Sim |
| Hash de senha | `identity.users.password_hash` | Usuário | Autenticação | Execução de contrato | Vida da conta | PRIV-003 | Não (segredo) |
| Aceite de termos | `users.terms_version`, `terms_accepted_at` | Usuário | Prova de aceite | Execução de contrato | Vida da conta + 5 anos pseudonimizado (premissa) | PRIV-003 | Sim |
| Conta não verificada | `identity.users` (status pendente) | Pessoa | Concluir cadastro | Procedimentos preliminares | 7 dias | AUTH-001.FR-08 | — |
| Tokens de verificação/reset | `identity.user_tokens` (hash) | Usuário | Verificar posse de e-mail | Execução de contrato | Até consumo/expiração + 7 dias | Job de limpeza | Não |
| ID externo Google, e-mail no vínculo | `identity.user_external_logins` | Usuário | Login social | Execução de contrato | Até desvincular / excluir | AUTH-005, PRIV-003 | Sim |
| IP, User-Agent, rótulo de dispositivo | `identity.sessions` | Usuário | Segurança, gestão de dispositivos | Legítimo interesse | Sessão ativa; anonimizado 90 dias após o fim | AUTH-006.FR-12 | Sim (sessões ativas) |
| Refresh tokens (hash) | `identity.refresh_tokens` | Usuário | Manter sessão | Execução de contrato | Usados/expirados apagados após 30 dias | AUTH-006.FR-12 | Não |
| Contadores de falha/lockout | `identity.users` | Usuário | Proteção contra abuso | Legítimo interesse | Zerados no login/reset | AUTH-007 | Não |
| Memberships (org, papel, datas) | `orgs.memberships` | Usuário | Participação em orgs | Execução de contrato (org cliente) | Vida da org; `Removed` mantido para histórico, pseudonimizado na exclusão de conta | PRIV-003, TEN-005 | Sim |
| E-mail convidado | `orgs.invitations.email` | Convidado (talvez sem conta) | Enviar convite | Legítimo interesse (org) | 30 dias após estado final | Job de convites (MEM-001) | Sim, se titular tiver conta com o e-mail |
| Membros de equipe | `teams.team_members` | Usuário | Organização interna | Execução de contrato (org) | Vida da equipe/membership | MEM-003, PRIV-003 | Sim |
| Eventos de auditoria (ator, nome, IP) | `audit.audit_events` | Usuário/terceiros | Segurança e prestação de contas | Legítimo interesse | Por plano (30/365 d); `scope=user` 365 d; IP anonimizado em 90 d | AUD-003 | Sim (eventos em que é ator ou titular) |
| Mensagens de e-mail enfileiradas | `infra.outbox_messages` | Destinatário | Entrega de e-mail | Execução de contrato | Processadas apagadas após 7 dias; dead-letter 30 dias | Job da outbox | Não |
| Assinatura (ids do provedor) | `billing.subscriptions` | Org | Cobrança | Execução de contrato | Vida da org + obrigação fiscal (avaliar) | TEN-005 | Não (dado da org) |
| Payload de webhook minimizado | `billing.webhook_events` | Org | Processar pagamentos | Execução de contrato | 90 dias | BIL-003.FR-09 | Não |
| `last_active_organization_id` | `identity.users` | Usuário | Conveniência de navegação | Execução de contrato | Vida da conta | PRIV-003 | Sim |
| Logs e traces | Coletor OTLP local | Usuário | Operação e diagnóstico | Legítimo interesse | Local: volátil (Aspire Dashboard em memória) | OBS-003 (redação) | Não |

**Premissa PRIV-001.P-01:** retenção do comprovante de aceite de termos após exclusão (5 anos, pseudonimizado) é placeholder até revisão jurídica.

## 6. NFR relevantes
NFR-PRIV-01, NFR-PRIV-02, NFR-PRIV-05, NFR-MNT-05.

## 7. Fluxos
PR altera schema com dado pessoal → desenvolvedor marca a coluna e atualiza `inventory.yaml` + tabela §5 → CI (teste FR-03) passa → revisor confere finalidade/retenção.

## 8. Cenários de erro e limites
| Situação | Comportamento |
|---|---|
| Coluna marcada sem entrada no inventário | CI falha |
| Entrada no inventário sem coluna correspondente | CI falha (inventário desatualizado) |

## 9. Critérios de aceite
- **PRIV-001.AC-01** — O teste de inventário falha se uma coluna `[PersonalData]` for adicionada sem entrada em `inventory.yaml`, e vice-versa.
- **PRIV-001.AC-02** — Para cada linha com retenção finita, existe teste de integração do job correspondente (referenciado no inventário).
- **PRIV-001.AC-03** — A tabela §5 e `inventory.yaml` estão consistentes (teste que compara os nomes de colunas listados).
- **PRIV-001.AC-04** — Nenhum dado pessoal fora do inventário é coletado pelos formulários do R1 (revisão do checklist de UX + teste de schema).

## 10. Contratos
Nenhum endpoint. Artefato `inventory.yaml` (formato definido na Fase C).

## 11. Impacto no modelo de dados
Anotações no modelo EF; nenhuma tabela nova.

## 12. Autorização e segurança
O inventário não contém dados reais, apenas metadados de schema.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Comparação modelo × inventário | Unit/Arquitetura | AC-01, AC-03 |
| Referência job ↔ teste | Arquitetura (meta) | AC-02 |

## 14. Dependências e riscos
Risco de o inventário virar documento morto → teste no CI torna a divergência visível.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
