# TEAM-002 — Membros e líderes de equipe

| Campo | Valor |
|---|---|
| ID | TEAM-002 |
| Status | Em revisão |
| Release / Milestone | R1 / M6 |
| Dependências | TEAM-001, MEM-003, AUTHZ-002 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir definir a composição das equipes e seus líderes, delegando aos Managers a gestão das equipes que lideram.

## 2. Contexto e escopo
- **Dentro:** listar membros da equipe, adicionar, remover, definir/retirar líder, escopo do Manager líder.
- **Fora:** criação/edição da equipe (TEAM-001).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Owner, Admin | `teams.manage` — qualquer equipe da org |
| Manager | `teams.manage_members` — apenas equipes onde é líder (`is_lead`) |
| Todos os membros | `teams.read` — ver composição |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| TEAM-002.FR-01 | Listar membros da equipe: `membershipId`, nome, papel na org, status do membership (suspensos marcados), `isLead`, `addedAt`; ordenado por líderes e nome; paginação por cursor. | MUST |
| TEAM-002.FR-02 | Adicionar membership `Active` da mesma org à equipe (`isLead` opcional, só para `teams.manage`). | MUST |
| TEAM-002.FR-03 | Remover membro da equipe. | MUST |
| TEAM-002.FR-04 | Definir/retirar líder (`PATCH { isLead }`), somente `teams.manage` (MEM-P-06). | MUST |
| TEAM-002.FR-05 | **Escopo do Manager:** pode adicionar e remover membros **não líderes** nas equipes que lidera; não pode alterar liderança, nem remover a si mesmo como líder, nem agir em outras equipes (resource-based, AUTHZ-002). | MUST |
| TEAM-002.FR-06 | Auditoria: `team.member_added`, `team.member_removed`, `team.lead_changed { isLead }`. | MUST |
| TEAM-002.FR-07 | UI: detalhe da equipe com lista de membros, "Adicionar membros" (busca entre membros ativos da org que ainda não estão na equipe, seleção múltipla), remover com confirmação, alternar líder; ações exibidas conforme permissão e escopo. | MUST |
| TEAM-002.FR-08 | Adicionar vários membros numa única requisição (`membershipIds[]`, até 50), atômica. | SHOULD |

## 5. Regras de negócio
- **TEAM-002.BR-01 — Líder:** `is_lead = true` exige papel Manager, Admin ou Owner; ao rebaixar alguém para Member, perde a liderança em todas as equipes (MEM-003.FR-04).
- **TEAM-002.BR-02:** só memberships `Active` podem ser adicionados; suspensos permanecem se já estavam; removidos saem (BR-12).
- **TEAM-002.BR-03:** referência a membership de outra org é impossível no banco (FK composta, TEN-002.FR-11) e resulta em 404 na API.
- Equipe excluída (TEAM-001.FR-06) não aceita operações de composição (404).

## 6. NFR relevantes
NFR-CON-02 (inserção duplicada concorrente tratada pela PK), NFR-PERF-03, NFR-A11Y-01/02.

## 7. Fluxos
Manager Carla (líder de "Produto") → detalhe → "Adicionar membros" → seleciona Bruno → `POST` → 201 → Bruno listado.
Carla tenta abrir "Vendas" (não lidera) → vê a composição, sem ações.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Sem permissão / Manager fora do escopo | 403 | `authz.forbidden` |
| Manager tentando definir líder ou remover líder | 403 | `authz.forbidden` |
| Membership não `Active` | 409 | `team.member_not_active` |
| Já é membro da equipe | 409 | `team.already_member` |
| Líder com papel Member | 409 | `team.lead_requires_manager` |
| Equipe/membership de outra org, equipe excluída | 404 | `resource.not_found` |
| Mais de 50 ids no lote | 400 | `validation.failed` |

## 9. Critérios de aceite
- **TEAM-002.AC-01** — Dado Admin, quando adiciona Bruno (Member ativo) a "Produto", então recebe 201 e `team.member_added`.
- **TEAM-002.AC-02** — Dado Admin, quando marca Carla (Manager) como líder, então recebe 200 e `team.lead_changed`; quando marca Bruno (Member), recebe 409 `team.lead_requires_manager`.
- **TEAM-002.AC-03** — Dada Carla líder de "Produto", quando adiciona/remove membros não líderes de "Produto", então funciona; quando tenta o mesmo em "Vendas", recebe 403; quando tenta definir líder ou remover outro líder, recebe 403.
- **TEAM-002.AC-04** — Dado Member, quando tenta adicionar alguém, então recebe 403; quando lista a composição, recebe 200.
- **TEAM-002.AC-05** — Dado membership suspenso, quando é adicionado, então recebe 409 `team.member_not_active`.
- **TEAM-002.AC-06** — Dado `membershipId` de outra org, então recebe 404 e nada é inserido.
- **TEAM-002.AC-07** — Dadas duas adições simultâneas do mesmo membro, então exatamente uma retorna 201 e a outra 409 `team.already_member`.
- **TEAM-002.AC-08** — Dado lote de 3 ids com 1 inválido (suspenso), então nada é inserido (atomicidade) e o erro aponta o id.
- **TEAM-002.AC-09** — Dado Manager líder rebaixado a Member (MEM-003), então deixa de ter ações na equipe e `isLead=false`.
- **TEAM-002.AC-10** — UI: o seletor "Adicionar membros" lista apenas membros ativos fora da equipe; ações respeitam o escopo; sem violações axe *serious/critical*.

## 10. Contratos
```
GET    /api/v1/orgs/{orgId}/teams/{teamId}/members?limit=25&cursor=
200 { "items": [ { "membershipId", "displayName", "role", "membershipStatus", "isLead", "addedAt" } ], "nextCursor" }
POST   /api/v1/orgs/{orgId}/teams/{teamId}/members { "membershipIds": ["…"], "isLead": false } → 201 { "added": [ … ] }
PATCH  /api/v1/orgs/{orgId}/teams/{teamId}/members/{membershipId} { "isLead": true } → 200
DELETE /api/v1/orgs/{orgId}/teams/{teamId}/members/{membershipId} → 204
```

## 11. Impacto no modelo de dados
`teams.team_members` com PK `(organization_id, team_id, membership_id)`, FKs compostas para `teams` e `memberships`, índice `(organization_id, membership_id)` para "equipes de um membro".

## 12. Autorização e segurança
`teams.read`, `teams.manage`, `teams.manage_members` + handler resource-based `TeamLeadScopeHandler` (AUTHZ-002) que verifica `is_lead` do ator na equipe alvo.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Regras de líder e escopo como funções puras | Unit | BR-01, FR-05 |
| Adição/remoção/liderança | Integração API | AC-01, AC-02, AC-05, AC-08 |
| Escopo do Manager e Member | Integração (matriz AUTHZ) | AC-03, AC-04, AC-09 |
| Isolamento (membership de outra org) | Integração | AC-06 |
| Concorrência | Integração | AC-07 |
| Detalhe da equipe | Componente + E2E | AC-10 |

## 14. Dependências e riscos
Nenhum relevante.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
