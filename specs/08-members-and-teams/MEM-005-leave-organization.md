# MEM-005 — Sair da organização

| Campo | Valor |
|---|---|
| ID | MEM-005 |
| Status | Em revisão |
| Release / Milestone | R1 / M4 |
| Dependências | MEM-004, TEN-002, TEN-003, TEN-005 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que qualquer membro deixe voluntariamente uma organização, sem deixá-la sem Owner.

## 2. Contexto e escopo
- **Dentro:** saída voluntária de membro ativo ou suspenso, efeitos em equipes e preferências, orientação quando é o último Owner.
- **Fora:** remoção por terceiros (MEM-003); exclusão de conta (PRIV-003).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Membro | Membership `Active` ou `Suspended` (MEM-P-04) |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| MEM-005.FR-01 | `POST /orgs/{orgId}/members/me/leave` disponível a qualquer membership `Active` ou `Suspended`; o `TenantResolutionFilter` abre exceção apenas para esta rota (TEN-002.FR-03). | MUST |
| MEM-005.FR-02 | Efeitos na transação com lock da org: membership → `Removed` (`removal_reason=left`); remoção de todas as equipes; checagem BR-01 (MEM-004); evento `member.left`; e-mail aos Owners informando a saída. | MUST |
| MEM-005.FR-03 | Se o usuário for o último Owner: 409 `org.last_owner`; se também for o único membro, a resposta inclui `suggestion: "delete_organization"` e a UI oferece a exclusão (TEN-005). | MUST |
| MEM-005.FR-04 | Se `users.last_active_organization_id` apontar para a org, é limpo. | MUST |
| MEM-005.FR-05 | UI: Configurações → "Sair da organização" com diálogo de confirmação (consequências: perda de acesso, saída das equipes, reingresso só por novo convite); após sair, a SPA invalida a lista de orgs e navega para outra org, seletor ou onboarding. | MUST |
| MEM-005.FR-06 | Org `PendingDeletion`: sair é permitido (exceção à regra somente leitura, BR-17), exceto para o último Owner. | SHOULD |

## 5. Regras de negócio
BR-01, BR-12. MEM-P-04.

## 6. NFR relevantes
NFR-CON-02, NFR-A11Y-01.

## 7. Fluxos
Bruno → Configurações → Sair → confirma → `POST …/members/me/leave` → 204 → SPA vai para a próxima org.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Último Owner | 409 | `org.last_owner` (+ `suggestion`) |
| Sem membership / já `Removed` / org de outra pessoa | 404 | `resource.not_found` |

## 9. Critérios de aceite
- **MEM-005.AC-01** — Dado Member em 2 equipes, quando sai, então recebe 204, o membership fica `Removed(left)`, não está em nenhuma equipe, há `member.left` e e-mail para os Owners na outbox.
- **MEM-005.AC-02** — Dado membro suspenso, quando sai, então recebe 204 (exceção ao bloqueio de suspensão); qualquer outra rota de tenant continua 403 para ele até a saída.
- **MEM-005.AC-03** — Dado último Owner com outros membros, então recebe 409 `org.last_owner` sem `suggestion`; sendo o único membro, recebe `suggestion=delete_organization`.
- **MEM-005.AC-04** — Dado Owner com outro Owner ativo, quando sai, então recebe 204 e a org mantém 1 Owner.
- **MEM-005.AC-05** — Após sair, `GET /orgs` não lista a org, `GET /me` não a tem como última ativa e requests à org retornam 404.
- **MEM-005.AC-06** — Após sair, um novo convite para o mesmo e-mail pode ser aceito, criando novo membership (MEM-002.AC-09).
- **MEM-005.AC-07** — UI: diálogo com consequências e foco gerenciado; após sair, navegação correta conforme orgs restantes (E2E).

## 10. Contratos
```
POST /api/v1/orgs/{orgId}/members/me/leave → 204
409 { "code": "org.last_owner", "suggestion": "delete_organization" | null, … }
```

## 11. Impacto no modelo de dados
Sem tabelas novas.

## 12. Autorização e segurança
Rota de escopo próprio: age apenas sobre o membership do usuário autenticado; não aceita id de membership no corpo.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Saída e efeitos | Integração API | AC-01, AC-04, AC-05 |
| Suspenso pode sair | Integração API | AC-02 |
| Último Owner | Integração API | AC-03 |
| Reingresso | Integração | AC-06 |
| Diálogo e navegação | Componente + E2E | AC-07 |

## 14. Dependências e riscos
Nenhum relevante.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
