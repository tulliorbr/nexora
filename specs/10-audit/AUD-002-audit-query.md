# AUD-002 — Consulta de auditoria

| Campo | Valor |
|---|---|
| ID | AUD-002 |
| Status | Em revisão |
| Release / Milestone | R1 / M7 |
| Dependências | AUD-001, AUTHZ-001/002 (permissão `audit.read`), TEN-002, 12-api-contracts (paginação) |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que usuários autorizados investiguem o histórico da organização, e que cada usuário veja sua própria atividade de segurança.

## 2. Contexto e escopo
- **Dentro:** listagem paginada por cursor da auditoria da org com filtros; detalhe de evento; listagem "Minha atividade de segurança" (escopo `user`); tela correspondente.
- **Fora:** exportação CSV da auditoria da org (futuro), alertas, busca textual livre.

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Owner, Admin | Membership `Active` na org; permissão `audit.read` (AUTHZ-001) |
| Qualquer usuário autenticado | Para a própria atividade de segurança |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUD-002.FR-01 | `GET /api/v1/orgs/{orgId}/audit-events` lista eventos da org em ordem `occurred_at DESC, id DESC`, paginação por cursor (`limit` 25 padrão, máx. 100). | MUST |
| AUD-002.FR-02 | Filtros combináveis: `actorUserId`, `action` (múltiplos), `resourceType`, `resourceId`, `from`, `to` (ISO 8601, `from` inclusivo, `to` exclusivo). | MUST |
| AUD-002.FR-03 | Intervalo máximo de consulta: 366 dias; sem `from`, o padrão são os últimos 30 dias. | MUST |
| AUD-002.FR-04 | `GET /api/v1/orgs/{orgId}/audit-events/{eventId}` retorna o evento com metadados. | MUST |
| AUD-002.FR-05 | `GET /api/v1/me/security-events` lista os eventos `scope=user` do usuário autenticado, mesma paginação, filtros `action`, `from`, `to`. | MUST |
| AUD-002.FR-06 | A resposta inclui `actor` como `{ id, displayName, type }`; para usuários excluídos, `displayName` é o pseudônimo (PRIV-003). | MUST |
| AUD-002.FR-07 | Lista de ações disponíveis para o filtro: `GET /api/v1/audit-actions` (catálogo, com rótulo pt-BR). | SHOULD |
| AUD-002.FR-08 | UI: tabela responsiva (cartões no mobile), filtros persistidos na URL, "carregar mais", detalhe em painel lateral, estados de loading/vazio/erro. | MUST |
| AUD-002.FR-09 | Eventos fora da janela de retenção não aparecem (já expurgados por AUD-003); a UI informa a janela de retenção do plano atual. | MUST |

## 5. Regras de negócio
- Isolamento: a consulta usa o contexto de tenant resolvido no servidor (TEN-002) **e** o RLS; o `orgId` da rota é seletor (BR-11).
- Manager e Member não têm `audit.read` (matriz AUTHZ-001) → 403 `authz.forbidden` (membro da org sem permissão) — a org existe para eles, então 403 é correto (não 404).

## 6. NFR relevantes
NFR-PERF-01/02/03/04, NFR-SEC-01/02, NFR-A11Y-01–04.

## 7. Fluxos
Admin → menu "Auditoria" → lista dos últimos 30 dias → aplica filtro "ator = Bruno" e "ação = membros" → carrega mais → abre um evento → vê `before/after`.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Sem `audit.read` | 403 | `authz.forbidden` |
| Org de que não é membro ativo | 404 | `resource.not_found` |
| Cursor inválido/adulterado | 400 | `pagination.invalid_cursor` |
| Cursor gerado com filtros diferentes | 400 | `pagination.invalid_cursor` |
| `limit` > 100 ou < 1 | 400 | `validation.failed` |
| Intervalo > 366 dias ou `from >= to` | 400 | `validation.failed` |
| Evento de outra org pelo id | 404 | `resource.not_found` |

## 9. Critérios de aceite
- **AUD-002.AC-01** — Dados 60 eventos na org, quando um Admin lista com `limit=25`, então recebe 25 em ordem decrescente e um `nextCursor`; seguindo os cursores obtém os 60 sem duplicatas nem lacunas, mesmo com novos eventos inseridos durante a paginação.
- **AUD-002.AC-02** — Dados filtros `actorUserId` + `action`, então só eventos que atendem a ambos retornam.
- **AUD-002.AC-03** — Dado um Member da org, quando lista, então recebe 403 `authz.forbidden`.
- **AUD-002.AC-04** — Dado um Admin da OrgA, quando lista `/orgs/{OrgB}/audit-events` ou pede um evento da OrgB pelo id, então recebe 404.
- **AUD-002.AC-05** — Com o filtro de tenant da aplicação desativado no host de teste, a consulta da OrgA continua sem retornar eventos da OrgB (RLS).
- **AUD-002.AC-06** — Dado cursor adulterado (base64 alterado) ou reaproveitado com outros filtros, então recebo 400 `pagination.invalid_cursor`.
- **AUD-002.AC-07** — `/me/security-events` retorna apenas eventos `scope=user` do próprio usuário, nunca eventos de org nem de outros usuários.
- **AUD-002.AC-08** — Com 1 milhão de eventos na org (dataset de referência), a primeira página filtrada responde em p95 < 300 ms (verificação não bloqueante, NFR-PERF-01) e o plano de execução usa índice (teste de `EXPLAIN` bloqueante).
- **AUD-002.AC-09** — A listagem executa um número constante de comandos SQL independente do tamanho da página (sem N+1).
- **AUD-002.AC-10** — A tela de auditoria não tem violações axe *serious/critical*, funciona em 360 px e mantém filtros na URL ao recarregar.
- **AUD-002.AC-11** — Ator excluído aparece como "Usuário removido #xxxx" (pseudônimo) na lista.

## 10. Contratos
```
GET /api/v1/orgs/{orgId}/audit-events?limit=25&cursor=…&actorUserId=…&action=member.role_changed&action=member.removed&from=2026-11-01T00:00:00Z&to=2026-12-01T00:00:00Z
200 {
  "items": [ {
    "id": "0193…", "occurredAt": "2026-11-20T14:03:11.123Z",
    "action": "member.role_changed", "actionLabel": "Papel de membro alterado",
    "actor": { "id": "…", "displayName": "Ana Souza", "type": "user" },
    "resource": { "type": "membership", "id": "…" },
    "metadata": { "targetUserId": "…", "before": "Member", "after": "Admin" },
    "ip": "203.0.113.7", "traceId": "4bf9…"
  } ],
  "nextCursor": "eyJ…" | null
}
GET /api/v1/orgs/{orgId}/audit-events/{eventId} → 200 (item) | 404
GET /api/v1/me/security-events?limit=&cursor=&action=&from=&to= → 200 (mesmo formato)
```

## 11. Impacto no modelo de dados
Índices de 10-audit README §3. Nenhuma tabela nova.

## 12. Autorização e segurança
Permissão `audit.read` (AUTHZ-002) declarada no endpoint; isolamento duplo (aplicação + RLS); cursor assinado (HMAC) para impedir manipulação (12-api-contracts §6). A própria consulta de auditoria **não** é auditada (volume), mas gera traces.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Codificação/assinatura/validação de cursor | Unit | AC-06 |
| Paginação estável com inserções concorrentes | Integração | AC-01 |
| Filtros | Integração | AC-02 |
| Autorização e isolamento (app e RLS) | Integração | AC-03–05, AC-07 |
| Plano de execução e contagem de SQL | Integração | AC-08, AC-09 |
| Tela (filtros na URL, carregar mais, estados) | Componente + E2E | FR-08, AC-10, AC-11 |

## 14. Dependências e riscos
Volume alto em orgs Paid (365 dias) → índices compostos; particionamento avaliado em AUD-003.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
