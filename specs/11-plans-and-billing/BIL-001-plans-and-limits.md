# BIL-001 — Planos e limites

| Campo | Valor |
|---|---|
| ID | BIL-001 |
| Status | Em revisão |
| Release / Milestone | R1 / M8 (verificação reutilizada em M4 convites e M6 equipes) |
| Dependências | TEN-001, MEM-001, MEM-002, MEM-003, TEAM-001, AUD-003, AUTHZ-001 (`billing.manage`, `billing.read`) |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Definir os planos Free e Paid com limites configuráveis em banco e garantir que nenhuma operação ultrapasse os limites, inclusive sob concorrência.

## 2. Contexto e escopo
- **Dentro:** catálogo de planos e limites, cálculo de uso, verificação de limites no servidor, comportamento acima do limite após downgrade, endpoint e tela de plano/uso.
- **Fora:** cobrança (BIL-002), preços localizados, cupons, planos por assento (futuro).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Owner | `billing.manage` — vê e altera plano |
| Admin | `billing.read` — vê plano e uso (AUTHZ-001) |
| Sistema | Verifica limites em comandos de criação |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| BIL-001.FR-01 | Planos e limites em tabelas (`billing.plans`, `billing.plan_limits`) semeadas por migration; alterar valores não exige deploy de código. | MUST |
| BIL-001.FR-02 | Valores iniciais (P-08): **Free** — `members` 5, `teams` 2, `auditRetentionDays` 30; **Paid** — `members` 100, `teams` 50, `auditRetentionDays` 365. | MUST |
| BIL-001.FR-03 | Plano efetivo da org: `paid` se a assinatura está `Active` ou `PastDue` (dentro da tolerância, BIL-002); caso contrário `free`. | MUST |
| BIL-001.FR-04 | Uso de `members` = memberships `Active` + `Suspended` + convites `Pending` não expirados (BR-07). Uso de `teams` = equipes não excluídas. | MUST |
| BIL-001.FR-05 | Comandos que aumentam uso (criar convite, reenviar não conta, aceitar convite, reativar membro, criar equipe) verificam o limite **dentro da transação**, após `SELECT … FOR UPDATE` na linha da organização (serializa as verificações por org). | MUST |
| BIL-001.FR-06 | Aceitar convite **não** é bloqueado por limite se o convite já foi contado ao ser criado (o convite pendente ocupa a vaga); reativar membro suspenso não aumenta o uso (já contado). | MUST |
| BIL-001.FR-07 | Excesso → `409 plan.limit_reached` com `limit`, `current`, `max`, e auditoria `plan.limit_reached` (no máximo uma vez por limite por hora por org, para evitar ruído). | MUST |
| BIL-001.FR-08 | **Acima do limite após downgrade (BR-08):** nenhum dado é apagado; criações que aumentem o uso são bloqueadas até ficar abaixo do limite; edição, remoção e leitura continuam permitidas. | MUST |
| BIL-001.FR-09 | `GET /api/v1/orgs/{orgId}/plan` retorna plano efetivo, status da assinatura, limites, uso atual, `overLimit` por limite, `retentionDays`, `currentPeriodEnd`, `cancelAtPeriodEnd`. | MUST |
| BIL-001.FR-10 | `GET /api/v1/plans` lista planos públicos com limites e preço exibível (catálogo). | MUST |
| BIL-001.FR-11 | UI: barras de uso, aviso ao atingir 80%, banner persistente quando acima do limite, CTA de upgrade para Owner; Admin vê sem CTA. | MUST |

## 5. Regras de negócio
BR-07, BR-08. **BIL-001.BR-01:** convites expirados deixam de contar no momento da expiração (cálculo por `expires_at`, não pelo job). **BIL-001.BR-02:** o Owner nunca é impedido de remover membros/equipes, mesmo acima do limite.

## 6. NFR relevantes
NFR-CON-02 (concorrência), NFR-PERF-03 (contagem com índices), NFR-SEC-02.

## 7. Fluxos
```mermaid
sequenceDiagram
    participant H as Handler CreateInvitation
    participant L as ILimitChecker
    participant D as PostgreSQL
    H->>D: BEGIN; SELECT … FROM orgs.organizations WHERE id=@org FOR UPDATE
    H->>L: Ensure(org, "members", +1)
    L->>D: plano efetivo + contagem de uso
    alt dentro do limite
        H->>D: INSERT invitation + audit + outbox; COMMIT
    else excede
        H->>D: ROLLBACK (e grava plan.limit_reached em transação própria, com throttle)
        H-->>H: 409 plan.limit_reached
    end
```

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Convite/equipe além do limite | 409 | `plan.limit_reached` |
| Admin consultando plano | 200 | — (sem campos de ação) |
| Member consultando plano | 403 | `authz.forbidden` |
| Org alheia | 404 | `resource.not_found` |

## 9. Critérios de aceite
- **BIL-001.AC-01** — Dada org Free com 4 membros ativos, quando convido 1, então sucesso; quando convido o 6º (4 + 1 pendente + 1), então 409 `plan.limit_reached` com `limit=members, current=5, max=5`.
- **BIL-001.AC-02** — Dada org Free com 4 membros, quando 10 convites diferentes são criados em paralelo, então exatamente 1 é criado e 9 recebem 409.
- **BIL-001.AC-03** — Dado convite pendente que expira, então o uso diminui imediatamente após `expires_at`, sem depender do job.
- **BIL-001.AC-04** — Dada org Free com 2 equipes, quando crio a 3ª, então 409; após upgrade (assinatura `Active`), consigo criar.
- **BIL-001.AC-05** — Dada org Paid com 30 membros que faz downgrade, então os 30 continuam ativos; novo convite → 409; remover membro → 204; após ficar com 4 membros, convite → sucesso.
- **BIL-001.AC-06** — Alterar `plan_limits.value` no banco reflete na próxima verificação, sem reiniciar a API (cache, se houver, ≤ 60 s).
- **BIL-001.AC-07** — `GET /plan` retorna limites, uso, `overLimit` e `retentionDays` corretos para Free, Paid e Paid→Free.
- **BIL-001.AC-08** — Aceitar um convite pendente em org exatamente no limite funciona (vaga já reservada).
- **BIL-001.AC-09** — Member recebe 403 em `GET /plan`; Admin recebe 200 sem permissão de ação; tela mostra CTA apenas ao Owner.
- **BIL-001.AC-10** — A tela de plano mostra aviso aos 80% e banner acima do limite; sem violações axe *serious/critical*.

## 10. Contratos
```
GET /api/v1/plans
200 { "items": [ { "code": "free", "name": "Free", "priceCents": 0, "currency": "BRL", "limits": { "members": 5, "teams": 2, "auditRetentionDays": 30 } }, { "code": "paid", … } ] }

GET /api/v1/orgs/{orgId}/plan
200 {
  "plan": "free", "subscriptionStatus": "Free",
  "limits": { "members": 5, "teams": 2, "auditRetentionDays": 30 },
  "usage": { "members": 4, "teams": 2 },
  "overLimit": { "members": false, "teams": false },
  "retentionDays": 30, "currentPeriodEnd": null, "cancelAtPeriodEnd": false,
  "canManage": true
}
409 { "code": "plan.limit_reached", "limit": "members", "current": 5, "max": 5, … }
```

## 11. Impacto no modelo de dados
`billing.plans`, `billing.plan_limits` (seed por migration), `billing.subscriptions` (criada como `Free` na criação da org — TEN-001). Índices para contagem: `orgs.memberships (organization_id, status)`, `orgs.invitations (organization_id, status, expires_at)`, `teams.teams (organization_id) WHERE deleted_at IS NULL`.

## 12. Autorização e segurança
Limites só no servidor; a UI apenas reflete. Tabelas de plano são globais (sem tenant), somente leitura para o role da aplicação. `billing.subscriptions` é tenant-scoped com RLS.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Plano efetivo por status | Unit | FR-03 |
| Cálculo de uso (inclui pendentes não expirados) | Integração | FR-04, AC-03 |
| Limites de convites/equipes | Integração | AC-01, AC-04, AC-08 |
| Concorrência de convites | Integração (paralelo) | AC-02 |
| Downgrade acima do limite | Integração | AC-05 |
| Mudança de limites em tabela | Integração | AC-06 |
| Endpoint de plano e autorização | Integração API | AC-07, AC-09 |
| Tela de plano | Componente + E2E | AC-10 |

## 14. Dependências e riscos
O lock na linha da org serializa criações por org — aceitável no volume esperado; registrar métrica de espera de lock.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
