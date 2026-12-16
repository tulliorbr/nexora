# TEN-005 — Exclusão de organização com carência

| Campo | Valor |
|---|---|
| ID | TEN-005 |
| Status | Em revisão |
| Release / Milestone | R1 / M4 |
| Dependências | TEN-002, MEM-001, BIL-002, AUD-001, AUD-003, PRIV-003 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que um Owner exclua a organização de forma deliberada e reversível por um período de carência, após o qual os dados são expurgados.

## 2. Contexto e escopo
- **Dentro:** solicitar exclusão, período de carência (14 dias, P-10 do Discovery), cancelar, efeitos na org (somente leitura), notificações, expurgo por job, interação com assinatura e convites.
- **Fora:** restauração após o expurgo (impossível por definição); backup por org.

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Owner | Membership `Active` com papel Owner |
| Job de expurgo | Role `nexora_system` |
| Exclusão de conta (PRIV-003) | Usuário era o único membro → a org entra em `PendingDeletion` automaticamente (BR-15) |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| TEN-005.FR-01 | `POST /orgs/{orgId}/deletion { confirmation }` exige que `confirmation` seja igual ao slug atual **e** reautenticação recente da sessão (≤ 10 min, mecanismo `POST /api/v1/auth/reauthenticate` definido em PRIV-002.FR-03); sem ela → `403 auth.reauthentication_required`. | MUST |
| TEN-005.FR-02 | Efeitos na mesma transação: status `PendingDeletion`, `deletion_requested_at/by`, `purge_scheduled_at = now + 14 d`; convites `Pending` → `Canceled` (motivo `org_deletion`); evento `org.deletion_requested`; e-mail a todos os membros ativos via outbox. | MUST |
| TEN-005.FR-03 | Assinatura Paid ativa: solicitar cancelamento ao provedor pela abstração (BIL-002) no fim do período; falha do provedor não impede a solicitação (fica pendente na outbox com retry). | MUST |
| TEN-005.FR-04 | Durante a carência, a org é somente leitura (BR-17, TEN-002.FR-04); o banner informa a data do expurgo. | MUST |
| TEN-005.FR-05 | `DELETE /orgs/{orgId}/deletion` (qualquer Owner) cancela: status `Active`, limpa os campos de exclusão, evento `org.deletion_canceled`, e-mail aos membros. Convites cancelados não são restaurados. | MUST |
| TEN-005.FR-06 | Job diário de expurgo (role `nexora_system`) processa orgs com `purge_scheduled_at <= now`, em transação por org: exclui equipes, membros de equipe, convites, memberships, assinatura e eventos de auditoria da org; marca a org `Deleted`, apaga nome (substitui por `deleted-<id8>`) e libera o slug. | MUST |
| TEN-005.FR-07 | Após o expurgo permanece apenas um tombstone (`id`, `status=Deleted`, `deleted_at`) e um evento de plataforma `org.deleted` com o id da org (sem dados pessoais). | MUST |
| TEN-005.FR-08 | O expurgo é idempotente e retomável: falha numa org não afeta as demais; reexecução conclui o que faltou. | MUST |
| TEN-005.FR-09 | UI: Configurações → Zona de perigo: explicação das consequências, campo de confirmação digitando o slug, botão destrutivo; banner com "Cancelar exclusão" para Owners durante a carência. | MUST |

## 5. Regras de negócio
- Só Owners solicitam e cancelam (`org.delete`).
- `last_active_organization_id` de usuários apontando para a org expurgada é ignorado (TEN-003.BR).
- Org `Deleted` responde 404 em todas as rotas (TEN-002.FR-02).

## 6. NFR relevantes
NFR-CON-01, NFR-PRIV-02, NFR-AVL-02.

## 7. Fluxos
```mermaid
sequenceDiagram
    actor O as Owner
    participant A as API
    participant J as Job de expurgo
    O->>A: POST /orgs/A/deletion {confirmation:"acme"}
    A->>A: PendingDeletion, cancela convites, outbox (e-mails, cancelamento de assinatura), auditoria
    A-->>O: 202 {purgeScheduledAt}
    Note over A: 14 dias, somente leitura
    alt Owner cancela
        O->>A: DELETE /orgs/A/deletion
        A-->>O: 200 status Active
    else carência termina
        J->>J: expurgo por org (nexora_system)
        J->>J: tombstone + org.deleted
    end
```

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Não Owner | 403 | `authz.forbidden` |
| Confirmação errada | 400 | `org.deletion_confirmation_mismatch` |
| Sem reautenticação recente | 403 | `auth.reauthentication_required` |
| Já pendente | 409 | `org.pending_deletion` |
| Cancelar quando não pendente | 409 | `org.not_pending_deletion` |
| Org de outra pessoa | 404 | `resource.not_found` |

## 9. Critérios de aceite
- **TEN-005.AC-01** — Dado Owner com confirmação correta, então recebe 202 com `purgeScheduledAt = now + 14 d`, a org fica `PendingDeletion`, convites pendentes ficam `Canceled`, e há e-mails na outbox para cada membro ativo.
- **TEN-005.AC-02** — Dado Admin, quando solicita, então recebe 403.
- **TEN-005.AC-03** — Dada confirmação diferente do slug, então recebe 400 e nada muda; dada confirmação correta sem reautenticação nos últimos 10 min, então recebe 403 `auth.reauthentication_required`.
- **TEN-005.AC-04** — Durante a carência, `GET` de membros funciona e `POST` de equipe retorna 409 `org.pending_deletion`.
- **TEN-005.AC-05** — Dado Owner que cancela antes do prazo, então a org volta a `Active` e escritas voltam a funcionar.
- **TEN-005.AC-06** — Dado relógio em `purge_scheduled_at + 1 min`, quando o job roda, então não restam memberships, equipes, convites, assinatura nem eventos de auditoria da org; a org é tombstone `Deleted`, o slug fica disponível e existe `org.deleted`.
- **TEN-005.AC-07** — Dada falha simulada no expurgo da org X, então a org Y é expurgada; na reexecução, X é concluída.
- **TEN-005.AC-08** — Dada org com assinatura Paid ativa, quando a exclusão é solicitada, então existe mensagem de cancelamento para o provedor na outbox.
- **TEN-005.AC-09** — Após o expurgo, `GET /orgs/{id}` retorna 404 para ex-membros.
- **TEN-005.AC-10** — E2E: zona de perigo exige digitar o slug para habilitar o botão; banner com contagem e cancelamento aparece para Owners.

## 10. Contratos
```
POST /api/v1/orgs/{orgId}/deletion
{ "confirmation": "acme" }
202 { "status": "PendingDeletion", "purgeScheduledAt": "2026-12-29T18:00:00Z" }

DELETE /api/v1/orgs/{orgId}/deletion → 200 { "status": "Active" }
```

## 11. Impacto no modelo de dados
`organizations.deletion_requested_at`, `deletion_requested_by`, `purge_scheduled_at`, `deleted_at`; índice `organizations (purge_scheduled_at) WHERE status = 'PendingDeletion'`.

## 12. Autorização e segurança
`org.delete` (somente Owner). O expurgo roda fora de requests, com o role de sistema, com log estruturado por org. Confirmação por digitação reduz exclusões acidentais, e a reautenticação recente impede que uma sessão sequestrada exclua a org.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Solicitar/cancelar e efeitos | Integração API | AC-01–05, AC-08 |
| Job de expurgo com relógio falso | Integração (`nexora_system`) | AC-06, AC-07, AC-09 |
| Zona de perigo e banner | Componente + E2E | AC-10 |

## 14. Dependências e riscos
- Depende de AUD-003 para alinhar a retenção (eventos da org saem no expurgo).
- Risco: expurgo grande demais numa transação → processar em lotes por tabela dentro da mesma org, se necessário, mantendo idempotência.

**Nota:** a reautenticação reutiliza o mecanismo de PRIV-002 (coluna `identity.sessions.reauthenticated_at`); nenhum endpoint novo nesta spec.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
