# TEN-002 — Resolução de tenant e isolamento (aplicação + RLS)

| Campo | Valor |
|---|---|
| ID | TEN-002 |
| Status | Em revisão |
| Release / Milestone | R1 / M3 |
| Dependências | AUTH-006, AUTHZ-002 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Garantir que nenhum usuário leia, altere ou exclua dados de uma organização da qual não é membro ativo, por nenhum caminho, com duas camadas independentes de proteção.

## 2. Contexto e escopo
- **Dentro:** resolução do tenant por request, `ITenantContext`, filtros globais, interceptores de escrita e de contexto RLS, roles de banco, políticas RLS, testes de arquitetura e a **suíte de isolamento** que cobre os cenários de segurança obrigatórios.
- **Fora:** a matriz de permissões em si (AUTHZ-001); regras de cada recurso (specs de MEM, TEAM, AUD, BIL).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Usuário autenticado | Sessão ativa (AUTH-006) |
| Atacante | Usuário autenticado legítimo de outra org, ou ex-membro |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| TEN-002.FR-01 | Rotas de tenant (`/api/v1/orgs/{orgId}/**`) passam pelo `TenantResolutionFilter` (README §2.1); handler nunca executa sem `ITenantContext` resolvido. | MUST |
| TEN-002.FR-02 | Resolução: `orgId` inválido, org inexistente, `Deleted`, sem membership ou membership `Removed` → **404 `resource.not_found`** (não revela existência). | MUST |
| TEN-002.FR-03 | Membership `Suspended` → 403 `org.membership_suspended` (o usuário já sabe que a org existe). Exceção: `POST …/members/me/leave` (MEM-005). | MUST |
| TEN-002.FR-04 | Org `PendingDeletion`: leituras permitidas; escritas → 409 `org.pending_deletion`, exceto cancelar a exclusão (TEN-005). | MUST |
| TEN-002.FR-05 | Recursos filhos (`/orgs/{orgId}/teams/{teamId}` etc.) são buscados **dentro** do tenant; recurso de outra org é indistinguível de inexistente (404). | MUST |
| TEN-002.FR-06 | Filtro global do EF Core em toda entidade `ITenantScoped`; teste de arquitetura falha se alguma entidade com `OrganizationId` não estiver registrada com filtro. | MUST |
| TEN-002.FR-07 | `SaveChangesInterceptor` preenche `organization_id` em inserts e rejeita alteração de `organization_id` ou gravação para org diferente do contexto. | MUST |
| TEN-002.FR-08 | Transação explícita por request autenticado que toque dados com RLS, com `set_config('app.user_id'/'app.org_id', …, true)` no início (README §2.2). | MUST |
| TEN-002.FR-09 | API conecta como `nexora_app` (sem `BYPASSRLS`, sem ownership); migrations como `nexora_owner`; jobs/webhooks como `nexora_system` via `SystemDbContext`. | MUST |
| TEN-002.FR-10 | Políticas RLS (`ENABLE` + `FORCE`) em todas as tabelas de tenant listadas no README §2.2, versionadas em migrations (NFR-MIG-04). | MUST |
| TEN-002.FR-11 | FKs compostas com `organization_id` entre tabelas de tenant (README §2.4). | MUST |
| TEN-002.FR-12 | Teste de arquitetura: `IgnoreQueryFilters()` só em classes `*CrossTenantQueries`; `SystemDbContext` não pode ser dependência de endpoints/handlers HTTP. | MUST |
| TEN-002.FR-13 | Tentativa bloqueada pela camada 2 (erro de política RLS — `42501`/`new row violates row-level security policy`) é registrada como **evento de segurança** (log `Warning` + métrica `nexora.tenancy.rls_violations`), pois indica falha da camada 1. | MUST |
| TEN-002.FR-14 | Logs e spans de requests de tenant carregam `org_id` e `membership_id` (NFR-OBS-01). | MUST |

## 5. Regras de negócio
BR-09, BR-11, BR-17. TEN-P-02 (sem cache de membership).

## 6. NFR relevantes
NFR-SEC-01, NFR-SEC-02, NFR-CON-01, NFR-MIG-04, NFR-PERF-04 (índices começando por `organization_id`), NFR-OBS-01.

## 7. Fluxos
```mermaid
sequenceDiagram
    participant C as Cliente
    participant F as TenantResolutionFilter
    participant U as Unit of Work
    participant D as PostgreSQL (nexora_app)
    participant H as Handler
    C->>F: GET /api/v1/orgs/{orgId}/teams (cookie de sessão)
    F->>D: SELECT membership WHERE organization_id=@orgId AND user_id=@sub
    alt ausente / Removed / org inexistente
        F-->>C: 404 resource.not_found
    else Suspended
        F-->>C: 403 org.membership_suspended
    else Active
        F->>U: ITenantContext(orgId, membershipId, role)
        U->>D: BEGIN; set_config('app.org_id', orgId, true)
        U->>H: executa (autorização por permissão — AUTHZ-002)
        H->>D: SELECT … (filtro EF + RLS)
        U->>D: COMMIT (contexto RLS descartado)
        H-->>C: 200
    end
```

A própria consulta de membership no filtro é feita com `app.user_id` definido, coberta pela política `own_memberships_read`.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Org de outra pessoa / inexistente / `orgId` malformado | 404 | `resource.not_found` |
| Recurso filho de outra org na rota da minha org | 404 | `resource.not_found` |
| Membership suspenso | 403 | `org.membership_suspended` |
| Escrita em org pendente de exclusão | 409 | `org.pending_deletion` |
| Sem sessão | 401 | `auth.unauthenticated` |
| Falha da camada 1 bloqueada pelo RLS | 404 (leitura: linhas invisíveis) / 500 genérico (escrita) | `resource.not_found` / `internal.error` + evento de segurança |

## 9. Critérios de aceite (suíte de isolamento obrigatória)

Fixture padrão: orgs **A** e **B**; usuário `ana` Owner de A; usuário `beto` Owner de B; recursos (equipe, convite, membro, evento de auditoria, assinatura) em ambas.

- **TEN-002.AC-01 — leitura cruzada:** Dado `ana`, quando faz `GET` em **todo** endpoint de tenant com `orgId=B` (e ids de recursos de B), então todas as respostas são 404 `resource.not_found` com corpo idêntico ao de um id aleatório inexistente.
- **TEN-002.AC-02 — alteração/exclusão cruzada:** Dado `ana`, quando faz `PATCH/PUT/POST/DELETE` em todo endpoint de tenant de B, então recebe 404 e nenhum dado de B muda (comparação de snapshot do banco antes/depois).
- **TEN-002.AC-03 — recurso de B na rota de A:** Dado `ana`, quando acessa `/orgs/A/teams/{teamIdDeB}` (e equivalentes para membros, convites), então recebe 404 e nada muda.
- **TEN-002.AC-04 — tenant adulterado no corpo/query/header:** Dado `ana`, quando cria uma equipe em `/orgs/A/teams` com `"organizationId": "B"` no corpo, `?orgId=B` na query e header `X-Org-Id: B`, então a equipe é criada **em A** e B não é afetada.
- **TEN-002.AC-05 — rota de B com credenciais de A:** Dado `ana`, quando troca apenas o `orgId` da rota para B mantendo um id de recurso de A, então recebe 404.
- **TEN-002.AC-06 — membro suspenso:** Dado `carla` suspensa em A, quando acessa qualquer endpoint de A, então recebe 403 `org.membership_suspended` (exceto `leave`) e continua acessando normalmente a org C onde está ativa.
- **TEN-002.AC-07 — membro removido:** Dado `davi` removido de A, quando acessa A com a mesma sessão, então recebe 404 **imediatamente** (sem janela de cache).
- **TEN-002.AC-08 — RLS com a camada 1 desligada:** Dado um host de teste com os filtros globais desabilitados e o `SaveChangesInterceptor` em modo permissivo, quando `ana` (contexto `app.org_id=A`) consulta e tenta gravar dados de B, então o PostgreSQL retorna zero linhas de B nas leituras e erro de política nas escritas; o evento de segurança de FR-13 é registrado.
- **TEN-002.AC-09 — sem contexto, sem linhas:** Dada uma conexão `nexora_app` sem `app.org_id` definido, quando consulta tabelas de tenant, então recebe zero linhas; quando insere, recebe erro de política.
- **TEN-002.AC-10 — vazamento via pool:** Dado pool com tamanho máximo 1, quando 200 requests alternados de `ana` (A) e `beto` (B) são executados concorrentemente, então nenhuma resposta contém dado da outra org e, após cada commit, `current_setting('app.org_id', true)` na conexão é vazio.
- **TEN-002.AC-11 — role da API:** Dada a conexão da API, então `rolbypassrls = false`, o role não é dono de nenhuma tabela, e toda tabela listada em README §2.2 tem `relrowsecurity` e `relforcerowsecurity` verdadeiros (teste de schema).
- **TEN-002.AC-12 — FK composta:** Dada inserção direta (SQL) de `team_members` referenciando membership de outra org, então o banco rejeita por violação de FK.
- **TEN-002.AC-13 — cobertura:** Um teste enumera todos os endpoints com `{orgId}` no `EndpointDataSource` e falha se algum não estiver no catálogo da suíte de isolamento (AC-01/02).
- **TEN-002.AC-14 — org pendente de exclusão:** Dada org A em `PendingDeletion`, então `GET` funciona e `POST /orgs/A/teams` retorna 409 `org.pending_deletion`.
- **TEN-002.AC-15 — arquitetura:** Testes NetArchTest falham se `IgnoreQueryFilters` for usado fora de `*CrossTenantQueries` ou se `SystemDbContext` for dependência de qualquer tipo no namespace de endpoints/handlers HTTP.

## 10. Contratos
Não cria endpoints; define o comportamento de todos os endpoints `/api/v1/orgs/{orgId}/**`. Corpo padrão de 404:
```json
{ "type": "https://nexora.local/problems/not-found", "title": "Recurso não encontrado", "status": 404, "code": "resource.not_found", "traceId": "…" }
```

## 11. Impacto no modelo de dados
Roles `nexora_owner`, `nexora_app`, `nexora_system`; políticas RLS; FKs compostas; índices `(organization_id, …)`; funções `SECURITY DEFINER` de MEM-002 (com `SET search_path` fixo e `REVOKE ALL … FROM PUBLIC` + `GRANT EXECUTE` só a `nexora_app`).

## 12. Autorização e segurança
- Ameaças: IDOR entre tenants, adulteração de tenant, ex-membro com sessão ativa, bug de query sem filtro, vazamento de contexto via pool, uso indevido de bypass, função `SECURITY DEFINER` com `search_path` sequestrável.
- O `ITenantContext` nunca é construído a partir de dados do cliente além do `orgId` da rota, sempre confirmado contra o membership.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| `TenantResolutionFilter` (estados de membership/org) | Unit + Integração | FR-02–04 |
| Suíte de isolamento data-driven (catálogo de endpoints × operações) | Integração API (Postgres real, `nexora_app`) | AC-01–07, AC-13, AC-14 |
| RLS com camada 1 desligada | Integração | AC-08, AC-09 |
| Pool e contexto | Integração (concorrência) | AC-10 |
| Schema: roles, RLS, FORCE, FKs compostas | Integração de schema | AC-11, AC-12 |
| Regras de arquitetura | NetArchTest | AC-15, FR-06, FR-12 |
| Isolamento na SPA (cache por `orgId`) | Unit TS | ver TEN-003 |

## 14. Dependências e riscos
- R-01 e R-02 do Discovery.
- Risco: a transação por request aumenta a duração de transações → requests de tenant são curtos; operações longas não existem no R1. Monitorar `pg_stat_activity` em testes de carga.
- Risco: desenvolvedores esquecerem de registrar novas tabelas com RLS → AC-11 lista as tabelas a partir das entidades `ITenantScoped` do modelo EF, não de uma lista manual.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
