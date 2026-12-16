# TEN-003 — Listar e trocar organização ativa

| Campo | Valor |
|---|---|
| ID | TEN-003 |
| Status | Em revisão |
| Release / Milestone | R1 / M3 |
| Dependências | TEN-001, TEN-002, AUTHZ-003 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que um usuário membro de várias organizações veja suas orgs e alterne entre elas sem misturar dados, inclusive com várias abas abertas em orgs diferentes.

## 2. Contexto e escopo
- **Dentro:** lista "minhas organizações", seletor de org na UI, contexto da org (papel e permissões), registro da última org usada, isolamento do cache da SPA por org.
- **Fora:** favoritos/ordenação personalizada de orgs.

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Usuário autenticado | Sessão ativa |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| TEN-003.FR-01 | `GET /api/v1/orgs` lista orgs onde o usuário tem membership `Active` ou `Suspended` (não `Removed`), com id, nome, slug, status da org, papel, status do membership; ordenado por nome. | MUST |
| TEN-003.FR-02 | `GET /api/v1/orgs/{orgId}` retorna o contexto da org: dados básicos, `myRole`, `myMembershipId`, `permissions` (lista efetiva, AUTHZ-003), plano e limites resumidos. | MUST |
| TEN-003.FR-03 | A org ativa é definida pela **URL** da SPA (`/o/{slug}/...`). A SPA resolve slug → id a partir da lista de FR-01; slug desconhecido → seletor com aviso "organização não encontrada". | MUST |
| TEN-003.FR-04 | `PUT /api/v1/me/active-organization` grava `users.last_active_organization_id` (usado no destino pós-login, AUTH-003.FR-08) após validar membership `Active`; não emite tokens nem altera a sessão. | MUST |
| TEN-003.FR-05 | Seletor no cabeçalho: lista orgs com papel; orgs com membership suspenso aparecem desabilitadas com o rótulo "acesso suspenso"; org `PendingDeletion` com rótulo "exclusão agendada"; ação "Nova organização". | MUST |
| TEN-003.FR-06 | As chaves do TanStack Query de dados de tenant começam por `['org', orgId, ...]`; trocar de org não reaproveita dados de outra org e o cache da org anterior é descartado após 5 min sem uso. | MUST |
| TEN-003.FR-07 | Abas diferentes podem estar em orgs diferentes simultaneamente sem interferência (a org não está no token nem em estado global compartilhado entre abas). | MUST |
| TEN-003.FR-08 | Ao receber 404 `resource.not_found` ou 403 `org.membership_suspended` no contexto da org (ex.: removido enquanto navegava), a SPA invalida a lista de orgs e leva ao seletor com mensagem adequada. | MUST |

## 5. Regras de negócio
- `last_active_organization_id` é preferência, não autorização; se apontar para org sem membership ativo, é ignorado e limpo na próxima leitura.

## 6. NFR relevantes
NFR-SEC-01, NFR-PERF-03 (lista sem N+1), NFR-A11Y-02 (seletor operável por teclado, padrão combobox/menu).

## 7. Fluxos
1. Usuário em `/o/acme/members` abre o seletor → escolhe "Beta".
2. SPA navega para `/o/beta` e chama `PUT /me/active-organization { organizationId }` (fire-and-forget com retry silencioso).
3. As queries de `['org', betaId, …]` são carregadas; nada de Acme é exibido.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| `PUT` com org sem membership ativo / inexistente | 404 | `resource.not_found` |
| `PUT` com membership suspenso | 403 | `org.membership_suspended` |
| Body inválido | 400 | `validation.failed` |

## 9. Critérios de aceite
- **TEN-003.AC-01** — Dado usuário Owner em A, Member em B, suspenso em C e removido de D, quando lista orgs, então vê A, B e C (C com `membershipStatus=Suspended`) e não vê D.
- **TEN-003.AC-02** — Dado `GET /orgs/A`, então a resposta inclui `myRole=Owner` e a lista de permissões do Owner; para B, a do Member.
- **TEN-003.AC-03** — Dado `PUT /me/active-organization` com B, então `GET /me` retorna `lastActiveOrganizationId=B`; com D (removido), retorna 404 e não altera.
- **TEN-003.AC-04** — A lista de orgs executa número constante de consultas SQL independentemente da quantidade de orgs (NFR-PERF-03).
- **TEN-003.AC-05** — SPA: dado que estou em A com membros carregados, quando troco para B, então nenhum dado de A é renderizado em B nem durante o carregamento (teste de componente com MSW e atraso artificial).
- **TEN-003.AC-06** — E2E: duas abas, uma em A e outra em B; ações em cada aba afetam apenas a respectiva org.
- **TEN-003.AC-07** — Dado que fui removido de A enquanto navegava, quando a próxima chamada retorna 404, então sou levado ao seletor com a mensagem "Você não tem mais acesso a esta organização".
- **TEN-003.AC-08** — Seletor operável só por teclado e sem violações axe *serious/critical*.
- **TEN-003.AC-09** — Dado slug inexistente na URL, então vejo o seletor com aviso, sem erro não tratado.

## 10. Contratos
```
GET /api/v1/orgs
200 { "items": [ { "id", "name", "slug", "status": "Active", "myRole": "Owner", "membershipStatus": "Active" } ] }

GET /api/v1/orgs/{orgId}
200 { "id", "name", "slug", "status", "timezone", "myRole": "Admin", "myMembershipId": "…",
      "permissions": ["org.read","members.read","members.invite", "…"],
      "plan": { "code": "free", "limits": { "members": 5, "teams": 2 }, "usage": { "members": 3, "teams": 1 } },
      "deletion": null }

PUT /api/v1/me/active-organization
{ "organizationId": "…" } → 204
```
Sem paginação em `GET /orgs`: o número de orgs por usuário é pequeno (limite de criação + convites); revisar se passar de 100.

## 11. Impacto no modelo de dados
`identity.users.last_active_organization_id` (FK lógica, sem FK física para `orgs`, por estar em outro módulo; validado na aplicação).

## 12. Autorização e segurança
- `GET /orgs` usa a política `own_memberships_read` (escopo do usuário).
- `GET /orgs/{orgId}` passa pelo `TenantResolutionFilter` e exige `org.read`.
- A lista de permissões retornada serve apenas à UI; o backend sempre reavalia (AUTHZ-002).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Lista por estado de membership | Integração API | AC-01, AC-04 |
| Contexto e permissões | Integração API | AC-02 |
| Última org ativa | Integração API | AC-03 |
| Isolamento do cache e chaves de query | Unit/Componente TS | FR-06, AC-05 |
| Multi-aba | E2E | AC-06 |
| Remoção durante navegação | Componente + E2E | AC-07 |
| Seletor (teclado, axe) | Componente | AC-08, AC-09 |

## 14. Dependências e riscos
Risco: dado sensível de A permanecer na memória da SPA após remoção → FR-08 invalida; não há persistência do cache em disco.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
