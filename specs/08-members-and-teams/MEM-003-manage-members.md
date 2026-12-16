# MEM-003 — Gerir membros: papel, suspensão, reativação e remoção

| Campo | Valor |
|---|---|
| ID | MEM-003 |
| Status | Em revisão |
| Release / Milestone | R1 / M4 |
| Dependências | TEN-002, AUTHZ-001, AUTHZ-002, MEM-004, TEAM-002, AUD-001 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que Owners e Admins mantenham a composição e os papéis da organização, cortando acesso imediatamente quando necessário, sem violar a hierarquia nem deixar a org sem Owner.

## 2. Contexto e escopo
- **Dentro:** listar/ver membros, mudar papel, suspender, reativar, remover; efeitos colaterais (equipes, liderança); notificações; auditoria.
- **Fora:** concessão/retirada de Owner e transferência (regras em MEM-004, mesmo endpoint de papel); saída voluntária (MEM-005).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Owner, Admin | Membership `Active`; org `Active` (escritas) |
| Todos os membros ativos | Listar/ver membros (`members.read`) |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| MEM-003.FR-01 | Listar membros com filtros `status` (padrão `Active,Suspended`), `role`, `teamId`, busca `q` (nome; e-mail só para quem tem `members.read_email`), ordenação por nome, paginação por cursor. | MUST |
| MEM-003.FR-02 | Campos: `membershipId`, `userId`, `displayName`, `email` (só com `members.read_email`, MEM-P-01), `role`, `status`, `joinedAt`, `teams` (id, nome, `isLead`). | MUST |
| MEM-003.FR-03 | Mudar papel (`PATCH { role }` com `If-Match`): ator só altera membros de nível **inferior** ao seu e só atribui papel ≤ ao seu (BR-03); papéis Owner seguem MEM-004. | MUST |
| MEM-003.FR-04 | Rebaixar alguém para Member remove automaticamente `is_lead` em todas as equipes (TEAM-002.BR-01), na mesma transação, com evento `team.lead_changed` por equipe. | MUST |
| MEM-003.FR-05 | Suspender (`POST …/suspend { reason? }`): só `Active` → `Suspended`; acesso à org bloqueado na próxima request (TEN-P-02); permanece em equipes (marcado como suspenso); conta no limite do plano (BR-07). | MUST |
| MEM-003.FR-06 | Reativar (`POST …/reactivate`): `Suspended` → `Active`; não altera a contagem do limite. | MUST |
| MEM-003.FR-07 | Remover (`DELETE …/members/{id}`): `Active`/`Suspended` → `Removed` (`removal_reason=removed`); remove das equipes da org (BR-12); convites emitidos por ele permanecem; libera vaga do limite. | MUST |
| MEM-003.FR-08 | Ações sobre si mesmo via esses endpoints são proibidas (`member.cannot_target_self`); para sair, MEM-005. | MUST |
| MEM-003.FR-09 | Todas as escritas usam o lock da linha da org (README §6) e verificam BR-01 (MEM-004) quando o alvo é Owner. | MUST |
| MEM-003.FR-10 | Auditoria: `member.role_changed { before, after }`, `member.suspended { reasonCode }`, `member.reactivated`, `member.removed`; e-mail ao membro afetado em suspensão e remoção. | MUST |
| MEM-003.FR-11 | UI: página Membros com tabela responsiva (cartões no mobile), filtros, busca, menu de ações por linha mostrando só ações permitidas (AUTHZ-003), diálogos de confirmação para suspender/remover com consequências explícitas, estados de loading/vazio/erro. | MUST |

## 5. Regras de negócio
BR-01, BR-02, BR-03, BR-07, BR-09, BR-12. MEM-P-01.

Matriz de quem pode agir sobre quem (além de ter `members.manage`):

| Ator \ Alvo | Owner | Admin | Manager | Member |
|---|:-:|:-:|:-:|:-:|
| Owner | ✅ (MEM-004, BR-01) | ✅ | ✅ | ✅ |
| Admin | — | — | ✅ | ✅ |

Papéis atribuíveis: Owner → qualquer; Admin → Admin, Manager, Member (mas não pode alterar outro Admin, pois o alvo precisa ser de nível inferior; pode **promover** um Manager/Member a Admin).

## 6. NFR relevantes
NFR-CON-02, NFR-CON-03, NFR-PERF-02, NFR-PERF-03, NFR-A11Y-01/02.

## 7. Fluxos
Admin → Membros → linha de Bruno → "Alterar papel" → Manager → `PATCH` → 200 → toast.
Admin → "Suspender" → diálogo com motivo opcional → confirmar → 200 → linha mostra "Suspenso".
Admin → "Remover" → diálogo "Bruno perderá o acesso e sairá de 2 equipes" → confirmar → 204.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Sem `members.manage` | 403 | `authz.forbidden` |
| Alvo de nível igual/superior, ou papel acima do permitido | 403 | `authz.insufficient_rank` |
| Alvo é o próprio ator | 409 | `member.cannot_target_self` |
| Deixaria a org sem Owner | 409 | `org.last_owner` |
| Suspender não `Active` / reativar não `Suspended` | 409 | `member.not_active` / `member.not_suspended` |
| Membro de outra org / `Removed` | 404 | `resource.not_found` |
| Versão divergente / sem `If-Match` no PATCH | 409 / 428 | `concurrency.conflict` / `concurrency.precondition_required` |
| Org pendente de exclusão | 409 | `org.pending_deletion` |

## 9. Critérios de aceite
- **MEM-003.AC-01** — Dado Member, quando lista membros, então vê nome, papel, status e equipes, **sem** e-mail; dado Admin, vê também o e-mail.
- **MEM-003.AC-02** — Dada org com 60 membros, quando lista com `limit=25`, então recebe 25 itens e `nextCursor`; seguindo os cursores, recebe os 60 sem repetição; número de consultas SQL constante (NFR-PERF-03).
- **MEM-003.AC-03** — Dado Admin, quando muda Member → Manager, então recebe 200 e `member.role_changed {before: Member, after: Manager}`.
- **MEM-003.AC-04** — Dado Admin, quando tenta mudar o papel de outro Admin ou de um Owner, ou promover alguém a Owner, então recebe 403 `authz.insufficient_rank`.
- **MEM-003.AC-05** — Dado Manager ou Member, quando tenta qualquer escrita de membros, então recebe 403 `authz.forbidden`.
- **MEM-003.AC-06** — Dado Manager líder de 2 equipes, quando rebaixado a Member, então perde `is_lead` nas 2 equipes na mesma transação, com eventos `team.lead_changed`.
- **MEM-003.AC-07** — Dado membro suspenso, então sua próxima request à org retorna 403 `org.membership_suspended`; após reativação, volta a acessar; a contagem do limite não muda em nenhum dos dois.
- **MEM-003.AC-08** — Dado membro removido, então sua próxima request retorna 404, ele não aparece em nenhuma equipe, um novo convite cabe no limite e convites que ele emitiu continuam `Pending`.
- **MEM-003.AC-09** — Dado Admin, quando tenta suspender/remover/alterar a si mesmo, então recebe 409 `member.cannot_target_self`.
- **MEM-003.AC-10** — Dadas duas alterações de papel com a mesma ETag, então a segunda recebe 409 `concurrency.conflict`.
- **MEM-003.AC-11** — Cada escrita gera exatamente um evento de auditoria do tipo esperado na mesma transação; suspensão e remoção geram e-mail ao afetado.
- **MEM-003.AC-12** — UI: o menu de ações de um Admin não mostra ações sobre Owners e Admins; diálogos de confirmação descrevem as consequências; tabela utilizável a 360 px; sem violações axe *serious/critical*.

## 10. Contratos
```
GET /api/v1/orgs/{orgId}/members?status=Active,Suspended&role=Manager&teamId=…&q=bru&limit=25&cursor=…
200 { "items": [ { "membershipId", "userId", "displayName", "email"?, "role", "status", "joinedAt", "teams": [ { "id", "name", "isLead" } ] } ], "nextCursor" }

GET    /api/v1/orgs/{orgId}/members/{membershipId} → 200 (item + ETag)
PATCH  /api/v1/orgs/{orgId}/members/{membershipId}   If-Match: …   { "role": "Manager" } → 200
POST   /api/v1/orgs/{orgId}/members/{membershipId}/suspend   { "reasonCode": "offboarding", "reason": "Fim de contrato" } → 200
POST   /api/v1/orgs/{orgId}/members/{membershipId}/reactivate → 200
DELETE /api/v1/orgs/{orgId}/members/{membershipId} → 204
```
`reason` de suspensão: até 500 caracteres, guardado em `memberships.suspension_note` e visível só a Owners/Admins; **não** entra nos metadados de auditoria, que usam apenas a categoria enum `reasonCode` (`policy`, `offboarding`, `security`, `other`), conforme AUD-001; **não** é enviado ao membro no e-mail.

## 11. Impacto no modelo de dados
`orgs.memberships` (colunas de suspensão/remoção), `teams.team_members` (remoção em cascata lógica pela aplicação na mesma transação), índices para filtros `(organization_id, status, role)`.

## 12. Autorização e segurança
`members.read`, `members.read_email`, `members.manage`, `members.manage_owners` (AUTHZ-001); checagem de nível no handler (resource-based, AUTHZ-002). Efeito imediato por ausência de cache de membership.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Regra de hierarquia ator × alvo × papel | Unit (tabela completa) | BR-03, §5 |
| Listagem, filtros, visibilidade de e-mail, paginação | Integração API | AC-01, AC-02 |
| Mudança de papel, suspensão, reativação, remoção | Integração API | AC-03–09, AC-11 |
| Concorrência otimista | Integração | AC-10 |
| Página de membros (menu condicional, diálogos, responsivo) | Componente + E2E | AC-12 |

## 14. Dependências e riscos
Risco: Admin mal-intencionado remove todos os Managers/Members → auditoria e e-mails aos afetados; Owners não podem ser afetados por Admins.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
