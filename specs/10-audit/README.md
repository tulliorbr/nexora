# 10 — Auditoria: visão geral

| Campo | Valor |
|---|---|
| Status | Em revisão |
| Última revisão | 2026-12-15 |

## 1. Specs desta área

| ID | Spec | Release | Milestone |
|---|---|---|---|
| [AUD-001](AUD-001-audit-recording.md) | Gravação de eventos de auditoria | R1 | M7 (infra de gravação já em M1 para eventos de identidade) |
| [AUD-002](AUD-002-audit-query.md) | Consulta de auditoria | R1 | M7 |
| [AUD-003](AUD-003-audit-retention.md) | Retenção de eventos | R1 | M7 |

## 2. Princípios
1. **Mesma transação:** um evento de auditoria só existe se a operação existiu, e vice-versa (NFR-CON-01).
2. **Imutável:** a aplicação só insere eventos. Atualizar ou apagar é privilégio exclusivo do job de retenção e da anonimização LGPD (PRIV-003), aplicado por um role de banco separado.
3. **Escopo:** cada evento tem escopo `organization` (com `organization_id`) ou `user` (eventos de identidade, `organization_id` nulo, visíveis ao próprio usuário).
4. **Minimização:** os metadados passam por uma lista de campos permitidos por ação. Nunca entram senhas, tokens, segredos, cookies ou conteúdo livre sensível.
5. **Consultável:** paginação por cursor e filtros indexados (NFR-PERF-01/02).

## 3. Modelo (visão)

```mermaid
erDiagram
    AUDIT_EVENTS {
        uuid id PK "UUIDv7 (ordenável no tempo)"
        text scope "organization|user"
        uuid organization_id "nulo quando scope=user"
        uuid subject_user_id "dono do evento quando scope=user"
        uuid actor_user_id "nulo para sistema"
        text actor_type "user|system|provider"
        text actor_display "nome no momento do evento (pseudonimizável)"
        text action "ex.: member.role_changed"
        text resource_type "ex.: membership"
        text resource_id
        jsonb metadata "somente campos permitidos"
        inet ip "opcional, anonimizado após retenção de IP"
        text trace_id
        timestamptz occurred_at
    }
```

Schema `audit`. Índices: `(organization_id, occurred_at DESC, id DESC)`, `(organization_id, actor_user_id, occurred_at DESC)`, `(organization_id, action, occurred_at DESC)`, `(organization_id, resource_type, resource_id)`, `(subject_user_id, occurred_at DESC) WHERE scope='user'`. Particionamento por mês é **adiado**: avaliar se o volume justificar (registrado em AUD-003).
