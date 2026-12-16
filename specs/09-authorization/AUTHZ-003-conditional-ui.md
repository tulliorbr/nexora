# AUTHZ-003 — UI condicional por permissão

| Campo | Valor |
|---|---|
| ID | AUTHZ-003 |
| Status | Em revisão |
| Release / Milestone | R1 / M5 |
| Dependências | AUTHZ-001, TEN-003 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Mostrar a cada usuário apenas o que ele pode fazer, com explicações claras quando uma ação existe mas está fora do seu alcance, mantendo o backend como autoridade.

## 2. Contexto e escopo
- **Dentro:** obtenção das permissões, helpers (`usePermission`, `<Can>`), guardas de rota, navegação condicional, tratamento global de 403, atualização das permissões quando o papel muda.
- **Fora:** regras de autorização (backend, AUTHZ-002).

## 3. Atores e pré-condições
Membros autenticados com org ativa.

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUTHZ-003.FR-01 | O contexto da org (`GET /orgs/{orgId}`) fornece `myRole`, `myMembershipId` e `permissions`; fica no cache do TanStack Query sob `['org', orgId, 'context']`. | MUST |
| AUTHZ-003.FR-02 | Hook `usePermission(p)` e componente `<Can permission="…">`; para regras de nível, helper `canActOnMember(myRole, targetRole)` espelhando BR-03 (só para UI). | MUST |
| AUTHZ-003.FR-03 | **Ocultar** itens de navegação e páginas inteiras sem a permissão de leitura (ex.: "Auditoria" sem `audit.read`, "Convites" sem `invitations.read`, "Plano" sem `billing.read`). | MUST |
| AUTHZ-003.FR-04 | **Ocultar** ações administrativas sem a permissão (ex.: "Convidar", "Nova equipe"). **Desabilitar com explicação** (tooltip/texto acessível) apenas quando o usuário tem a permissão mas uma regra contextual impede (ex.: Admin vendo a linha de um Owner: "Somente Owners podem alterar Owners"). | MUST |
| AUTHZ-003.FR-05 | Guarda de rota: acesso direto a URL sem permissão (ex.: `/o/acme/audit` como Member) mostra a página "Sem permissão" com link para o dashboard, sem chamar a API protegida. | MUST |
| AUTHZ-003.FR-06 | Tratamento global de 403 `authz.*`: toast "Você não tem permissão para esta ação" + invalidação do contexto da org (o papel pode ter mudado). 403 `org.membership_suspended` e 404 do contexto seguem TEN-003.FR-08. | MUST |
| AUTHZ-003.FR-07 | Contexto da org revalidado ao focar a janela e a cada 5 min, para refletir mudanças de papel feitas por outros. | SHOULD |
| AUTHZ-003.FR-08 | A UI nunca guarda permissões em storage persistente; elas vêm sempre do servidor. | MUST |

## 5. Regras de negócio
O backend é a autoridade; divergências entre UI e servidor resolvem-se a favor do servidor (FR-06).

## 6. NFR relevantes
NFR-A11Y-01/02 (elementos desabilitados com explicação acessível; não usar apenas cor), NFR-SEC-02.

## 7. Fluxos
Member abre o menu → não vê "Auditoria" nem "Convites". Admin abre a página Membros → linhas de Owners mostram ações desabilitadas com explicação. Papel de um Admin é rebaixado enquanto ele usa a app → próxima ação retorna 403 → toast + o contexto é recarregado → os botões administrativos somem.

## 8. Cenários de erro e limites
| Situação | Comportamento |
|---|---|
| 403 `authz.forbidden` / `authz.insufficient_rank` | Toast + invalidação do contexto |
| Rota sem permissão | Página "Sem permissão" |
| Contexto ainda carregando | Skeleton; nenhuma ação administrativa renderizada antes de saber as permissões |

## 9. Critérios de aceite
- **AUTHZ-003.AC-01** — Para cada papel, o menu exibe exatamente os itens previstos (teste de componente data-driven a partir da matriz de AUTHZ-001).
- **AUTHZ-003.AC-02** — Member não vê "Convidar", "Nova equipe", "Editar organização"; Admin vê; Owner vê também "Zona de perigo" e "Transferir propriedade".
- **AUTHZ-003.AC-03** — Admin vê ações desabilitadas na linha de um Owner, com explicação acessível (`aria-describedby`), e habilitadas na linha de um Member.
- **AUTHZ-003.AC-04** — Member acessando `/o/acme/audit` diretamente vê "Sem permissão" e nenhuma chamada a `/audit-events` é feita (MSW verifica).
- **AUTHZ-003.AC-05** — Ao receber 403 `authz.forbidden`, a UI exibe o toast e refaz `GET /orgs/{orgId}`; com o novo papel, os controles administrativos desaparecem.
- **AUTHZ-003.AC-06** — Antes de o contexto carregar, nenhum botão administrativo aparece (sem "piscar" de permissões).
- **AUTHZ-003.AC-07** — E2E por papel (Owner, Admin, Manager, Member) percorre as páginas principais e confirma visibilidade conforme a matriz; mesmo forçando a chamada pela UI (via console/rota), o backend retorna 403 (prova de que a UI não é o controle).
- **AUTHZ-003.AC-08** — Nenhuma permissão é encontrada em `localStorage`/`sessionStorage`.

## 10. Contratos
Consome `GET /api/v1/orgs/{orgId}` (TEN-003).

## 11. Impacto no modelo de dados
Nenhum.

## 12. Autorização e segurança
A UI condicional é usabilidade, não segurança; AC-07 garante que o backend nega mesmo quando a UI é contornada.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| `usePermission`, `<Can>`, `canActOnMember` | Unit TS | FR-02 |
| Menu e ações por papel | Componente (RTL + MSW) | AC-01–03, AC-06 |
| Guarda de rota | Componente | AC-04 |
| Tratamento global de 403 | Integração TS | AC-05 |
| Jornadas por papel | E2E | AC-07 |
| Storage | E2E | AC-08 |

## 14. Dependências e riscos
Risco: helper `canActOnMember` divergir da regra do backend → é só UI; testes de API são a referência, e a tabela de casos do helper reutiliza a mesma fixture de AUTHZ-001.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
