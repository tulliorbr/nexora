# TEAM-001 — Equipes

| Campo | Valor |
|---|---|
| ID | TEAM-001 |
| Status | Em revisão |
| Release / Milestone | R1 / M6 |
| Dependências | TEN-002, AUTHZ-002, BIL-001, AUD-001 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir organizar os membros em equipes dentro da organização, respeitando o limite de equipes do plano.

## 2. Contexto e escopo
- **Dentro:** criar, listar, ver, editar e excluir (logicamente) equipes; limite do plano; auditoria.
- **Fora:** composição e liderança (TEAM-002); equipes aninhadas; permissões por equipe sobre recursos (R2, com Projects).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Owner, Admin | `teams.manage`; org `Active` |
| Todos os membros ativos | `teams.read` |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| TEAM-001.FR-01 | Criar equipe com `name` e `description` opcional; nome único por org entre equipes não excluídas (comparação normalizada: trim, minúsculas, NFC). | MUST |
| TEAM-001.FR-02 | Criação com lock da linha da org verifica o limite de equipes (BR-07); excesso → 409 `plan.limit_reached`. | MUST |
| TEAM-001.FR-03 | Listar equipes da org (todos os membros) com nome, descrição, número de membros ativos, líderes; filtro `q`; ordenação por nome; paginação por cursor. | MUST |
| TEAM-001.FR-04 | Ver equipe (detalhe + ETag). | MUST |
| TEAM-001.FR-05 | Editar `name`/`description` com `If-Match` (MEM-P-06: somente `teams.manage`). | MUST |
| TEAM-001.FR-06 | Excluir: `deleted_at = now` (MEM-P-05); a equipe some das listagens e de `teams` nos membros; vínculos `team_members` permanecem para histórico, mas inativos; libera a vaga do limite; nome volta a ficar disponível. | MUST |
| TEAM-001.FR-07 | Auditoria: `team.created`, `team.updated { changes }`, `team.deleted`. | MUST |
| TEAM-001.FR-08 | UI: página Equipes com lista/cartões, criação em diálogo, página de detalhe, exclusão com confirmação mostrando o número de membros afetados; estados de loading/vazio ("Crie sua primeira equipe") e erro; aviso de limite com link ao plano para Owner. | MUST |

## 5. Regras de negócio
- **TEAM-001.BR-01 — Nome:** 2 a 60 caracteres após trim; sem caracteres de controle.
- **TEAM-001.BR-02 — Descrição:** até 500 caracteres, texto simples (renderizado sem HTML).
- BR-07, BR-17, MEM-P-05.

## 6. NFR relevantes
NFR-CON-02, NFR-CON-03, NFR-PERF-02, NFR-PERF-03, NFR-A11Y-01.

## 7. Fluxos
Admin → Equipes → "Nova equipe" → "Produto" → `POST` → 201 → detalhe da equipe (vazio) → adicionar membros (TEAM-002).

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Sem `teams.manage` | 403 | `authz.forbidden` |
| Nome inválido | 400 | `validation.failed` |
| Nome em uso | 409 | `team.name_taken` |
| Limite de equipes | 409 | `plan.limit_reached` (`resource: "teams"`) |
| Equipe de outra org / excluída | 404 | `resource.not_found` |
| Versão divergente / sem `If-Match` | 409 / 428 | `concurrency.conflict` / `concurrency.precondition_required` |
| Org pendente de exclusão | 409 | `org.pending_deletion` |

## 9. Critérios de aceite
- **TEAM-001.AC-01** — Dado Admin, quando cria "Produto", então recebe 201 e `team.created`.
- **TEAM-001.AC-02** — Dada equipe "Produto", quando cria " produto ", então recebe 409 `team.name_taken`; após excluir "Produto", criar "Produto" funciona.
- **TEAM-001.AC-03** — Dada org Free com 2 equipes (limite 2), quando cria a 3ª, então recebe 409 `plan.limit_reached`; dadas 3 criações paralelas com 1 vaga, então exatamente 1 é criada.
- **TEAM-001.AC-04** — Dado Manager ou Member, quando tenta criar/editar/excluir, então recebe 403; quando lista, recebe 200.
- **TEAM-001.AC-05** — Dada exclusão, então a equipe não aparece na lista nem no detalhe (404), não aparece em `teams` dos membros, e a vaga é liberada.
- **TEAM-001.AC-06** — Dadas duas edições com a mesma ETag, então a segunda recebe 409.
- **TEAM-001.AC-07** — A listagem traz contagem de membros e líderes sem N+1.
- **TEAM-001.AC-08** — Descrição com `<script>` é exibida como texto literal na UI (sem execução).
- **TEAM-001.AC-09** — UI: estados vazio/loading/erro, confirmação de exclusão, sem violações axe *serious/critical*.

## 10. Contratos
```
GET  /api/v1/orgs/{orgId}/teams?q=&limit=25&cursor=
200 { "items": [ { "id", "name", "description", "memberCount", "leads": [ { "membershipId", "displayName" } ] } ], "nextCursor" }
POST /api/v1/orgs/{orgId}/teams { "name": "Produto", "description": "…" } → 201
GET  /api/v1/orgs/{orgId}/teams/{teamId} → 200 + ETag
PATCH /api/v1/orgs/{orgId}/teams/{teamId}  If-Match  { "name"?, "description"? } → 200
DELETE /api/v1/orgs/{orgId}/teams/{teamId} → 204
```

## 11. Impacto no modelo de dados
`teams.teams` (README da área §5), RLS por org, único parcial `(organization_id, name_normalized) WHERE deleted_at IS NULL`.

## 12. Autorização e segurança
`teams.read` (todos), `teams.manage` (Owner, Admin). Saída de texto sempre escapada na SPA.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Normalização e validação de nome | Unit | BR-01, FR-01 |
| CRUD, unicidade, exclusão lógica | Integração API | AC-01, AC-02, AC-05, AC-06 |
| Limite com concorrência | Integração (paralelo) | AC-03 |
| Autorização por papel | Integração (matriz AUTHZ) | AC-04 |
| Contagem sem N+1 | Integração | AC-07 |
| Páginas de equipes | Componente + E2E | AC-08, AC-09 |

## 14. Dependências e riscos
Nenhum relevante.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
