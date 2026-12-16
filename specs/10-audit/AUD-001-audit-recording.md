# AUD-001 — Gravação de eventos de auditoria

| Campo | Valor |
|---|---|
| ID | AUD-001 |
| Status | Em revisão |
| Release / Milestone | R1 / M1 (infra + eventos de identidade), M7 (catálogo completo) |
| Dependências | TEN-002 (contexto de tenant e RLS), AUTH-*, MEM-*, TEAM-*, BIL-*, PRIV-003 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Registrar de forma confiável, imutável e minimizada quem fez o quê, em qual organização, sobre qual recurso e quando.

## 2. Contexto e escopo
- **Dentro:** API interna de gravação (`IAuditWriter`), catálogo de ações, lista de metadados permitidos por ação, gravação transacional, RLS e grants da tabela, captura de contexto (ator, IP, trace).
- **Fora:** consulta (AUD-002), retenção (AUD-003), exportação de auditoria da org (futuro), envio a SIEM externo (futuro).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Módulos da aplicação | Executando um comando de escrita dentro de uma unidade de trabalho |
| Sistema (jobs, webhooks) | `actor_type=system` ou `provider` |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUD-001.FR-01 | Todo comando de escrita listado no catálogo (§5.1) grava exatamente um evento por efeito de negócio, **na mesma transação** da alteração. | MUST |
| AUD-001.FR-02 | O evento captura automaticamente: `actor_user_id`, `actor_type`, `actor_display`, `organization_id` (do `ITenantContext`) ou `subject_user_id`, `ip`, `trace_id`, `occurred_at` (via `TimeProvider`). O chamador fornece apenas ação, recurso e metadados. | MUST |
| AUD-001.FR-03 | Metadados são validados contra a **allowlist** da ação; chave fora da allowlist faz a gravação **falhar** em Development/Test (exceção) e ser descartada com log de aviso em outros ambientes. | MUST |
| AUD-001.FR-04 | Mudanças registram `before`/`after` **apenas** dos campos de negócio permitidos (ex.: papel antigo/novo), nunca o objeto inteiro. | MUST |
| AUD-001.FR-05 | A aplicação conecta com um role que tem apenas `INSERT` e `SELECT` em `audit.audit_events`; `UPDATE`/`DELETE` só para o role do job de manutenção (AUD-003, PRIV-003). | MUST |
| AUD-001.FR-06 | RLS em `audit.audit_events`: `SELECT`/`INSERT` permitidos quando `organization_id = current_setting('app.org_id')` **ou** (`scope='user'` e `subject_user_id = current_setting('app.user_id')`). | MUST |
| AUD-001.FR-07 | Eventos de segurança do próprio usuário também são auditados (ex.: `user.refresh_reuse_detected`, `user.locked_out`). Negações por isolamento entre orgs seguem BR-03. | MUST |
| AUD-001.FR-08 | Falha ao gravar o evento aborta a operação inteira (rollback). | MUST |
| AUD-001.FR-09 | Ações idempotentes repetidas (mesma `Idempotency-Key`) não duplicam eventos. | MUST |

## 5. Regras de negócio

### 5.1 Catálogo de ações (R1)
| Ação | Escopo | Recurso | Metadados permitidos |
|---|---|---|---|
| `user.signed_up` | user | user | `method` |
| `user.email_verified` | user | user | `via` (`token`, `password_reset`, `google`) |
| `user.logged_in` | user | session | `method`, `deviceLabel` |
| `user.login_failed` | user | user | `reason` (`invalid_password`, `locked`), `failedCount` |
| `user.locked_out` | user | user | `until`, `lockoutCount` |
| `user.logged_out` | user | session | — |
| `user.password_reset` | user | user | `sessionsRevoked` |
| `user.password_changed` | user | user | `sessionsRevoked` |
| `user.session_revoked` | user | session | `reason` |
| `user.refresh_reuse_detected` | user | session | `tokenAgeSeconds` |
| `user.external_login_linked` | user | user | `provider`, `automatic` |
| `user.external_login_unlinked` | user | user | `provider` |
| `user.data_exported` | user | user | `format` |
| `user.deletion_requested` / `user.deleted` | user | user | — |
| `org.created` | organization | organization | `name`, `slug`, `plan` |
| `org.updated` | organization | organization | `changes` (campos permitidos: `name`, `slug`, `timezone` — conforme TEN-004) |
| `org.deletion_requested` / `org.deletion_canceled` / `org.deleted` | organization | organization | `scheduledFor` |
| `invitation.created` / `invitation.resent` | organization | invitation | `emailMasked`, `role`, `expiresAt` |
| `invitation.canceled` / `invitation.accepted` / `invitation.declined` / `invitation.expired` | organization | invitation | `emailMasked`, `role` |
| `member.role_changed` | organization | membership | `targetUserId`, `before`, `after` |
| `member.joined` | organization | membership | `targetUserId`, `role`, `via` (`org_creation`, `invitation`) |
| `member.suspended` / `member.reactivated` / `member.removed` / `member.left` | organization | membership | `targetUserId`, `reason?` (enum, não texto livre) |
| `org.ownership_transferred` | organization | organization | `fromUserId`, `toUserId` |
| `team.created` / `team.updated` / `team.deleted` | organization | team | `name`, `changes` |
| `team.member_added` / `team.member_removed` / `team.lead_changed` | organization | team | `targetUserId`, `isLead` |
| `plan.limit_reached` | organization | organization | `limit`, `current`, `max` |
| `subscription.checkout_started` / `subscription.activated` / `subscription.past_due` / `subscription.canceled` / `subscription.plan_changed` | organization | subscription | `plan`, `providerEventId`, `status` |
| `webhook.rejected` | system (sem org) | webhook | `provider`, `reason` — gravado só como log/métrica, não como evento de org |

O catálogo é código (enum + allowlist) com teste que garante que cada ação tem allowlist e está documentada aqui.

### 5.2 Regras
- **AUD-001.BR-01:** e-mails de terceiros (convidados) são gravados mascarados (`b***@exemplo.com`). E-mail completo nunca vai para metadados.
- **AUD-001.BR-02:** `actor_display` guarda o nome de exibição no momento do evento, para leitura histórica; é pseudonimizado na exclusão de conta (PRIV-003).
- **AUD-001.BR-03:** acessos negados por isolamento (404 cross-tenant) **não** geram evento de org (o ator não pertence à org); geram métrica `nexora.security.cross_tenant_denied` e log de aviso (OBS-001).
- **AUD-001.BR-04:** `metadata` limitado a 4 KB serializado.

## 6. NFR relevantes
NFR-CON-01, NFR-SEC-01, NFR-OBS-04, NFR-PRIV-01, NFR-MIG-04.

## 7. Fluxos
```mermaid
sequenceDiagram
    participant H as Handler (ex.: ChangeMemberRole)
    participant W as IAuditWriter
    participant U as Unit of Work (DbContext)
    participant D as PostgreSQL
    H->>U: altera membership
    H->>W: Record(member.role_changed, membership, {targetUserId, before, after})
    W->>W: valida allowlist, completa contexto
    W->>U: adiciona AuditEvent
    H->>U: SaveChanges (transação única)
    U->>D: UPDATE membership + INSERT audit_event + INSERT outbox
    D-->>U: commit (ou rollback total)
```

## 8. Cenários de erro e limites
| Situação | Comportamento |
|---|---|
| Chave de metadado fora da allowlist (dev/test) | Exceção → teste falha |
| Chave fora da allowlist (outros ambientes) | Chave descartada, log `Warning` com a ação |
| Falha no INSERT do evento | Rollback da operação; resposta 500 `internal.error` com `traceId` |
| `UPDATE`/`DELETE` em `audit_events` pelo role da aplicação | Negado pelo PostgreSQL (`permission denied`) |
| Evento de org sem `app.org_id` definido | Negado por RLS → falha da operação (bug detectado) |

## 9. Critérios de aceite
- **AUD-001.AC-01** — Dado que um Admin muda o papel de um membro, então existe exatamente um evento `member.role_changed` com `before`/`after`, ator, org, `trace_id` igual ao da requisição.
- **AUD-001.AC-02** — Dada uma falha forçada após a gravação do evento e antes do commit, então nem a alteração nem o evento persistem.
- **AUD-001.AC-03** — Dada uma tentativa de `UPDATE audit.audit_events` ou `DELETE` com o role da aplicação, então o PostgreSQL nega.
- **AUD-001.AC-04** — Dado `app.org_id = OrgA`, quando a aplicação tenta inserir evento com `organization_id = OrgB`, então o RLS nega.
- **AUD-001.AC-05** — Dado um metadado não permitido (ex.: `password`), em ambiente de teste, então a gravação lança exceção.
- **AUD-001.AC-06** — Varredura de todos os eventos gerados pela suíte de integração não encontra valores que pareçam senha, token (padrão base64url ≥ 32 chars em chaves suspeitas), cookie ou e-mail não mascarado de terceiros.
- **AUD-001.AC-07** — Para cada ação do catálogo existe ao menos um teste de integração que executa o comando correspondente e verifica o evento (teste de cobertura do catálogo).
- **AUD-001.AC-08** — Dada a repetição de um POST com a mesma `Idempotency-Key`, então existe um único evento.
- **AUD-001.AC-09** — Eventos de identidade têm `scope=user`, `organization_id` nulo e `subject_user_id` preenchido.
- **AUD-001.AC-10** — Convite a `bruno@exemplo.com` gera evento com `emailMasked = "b***@exemplo.com"` e sem o e-mail completo em qualquer campo.

## 10. Contratos
Interno (sem endpoint HTTP):
```csharp
public interface IAuditWriter
{
    void Record(AuditAction action, ResourceRef resource, object? metadata = null);
}
```
(Assinatura ilustrativa; definida na Fase C.)

## 11. Impacto no modelo de dados
Tabela `audit.audit_events` (README §3), roles `nexora_app` (INSERT/SELECT) e `nexora_system` (DELETE/UPDATE restrito), políticas RLS versionadas em migration.

## 12. Autorização e segurança
- Escrita é interna; não existe endpoint para criar eventos.
- Ameaças: adulteração do histórico (grants + sem endpoint), vazamento de dado sensível (allowlist + varredura), evento vazando entre orgs (RLS).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Validação de allowlist e mascaramento de e-mail | Unit | FR-03, BR-01 |
| Completar contexto (ator, org, trace, relógio) | Unit | FR-02 |
| Transacionalidade com falha forçada | Integração | AC-02 |
| Grants e RLS da tabela | Integração (Postgres real, role da app) | AC-03, AC-04 |
| Cobertura do catálogo | Integração (teste meta) | AC-07 |
| Varredura de segredos nos eventos | Integração | AC-06, AC-10 |
| Idempotência | Integração | AC-08 |

## 14. Dependências e riscos
- Depende do interceptor que define `app.org_id`/`app.user_id` por transação (TEN-002).
- Risco: desenvolvedores esquecerem de auditar um comando novo → teste de cobertura do catálogo + checklist de PR.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
