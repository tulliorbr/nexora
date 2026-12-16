# Backlog do R1

Formato: `T-<milestone>.<n>`. **Dep.** = tarefas que precisam estar concluídas antes. Cada tarefa termina com a DoD de PLAN-000 §1. Status: ⏳ a fazer · 🚧 em andamento · ✅ concluída.

## M0 — Fundação

| ID | Tarefa | Specs | Dep. | Status |
|---|---|---|---|---|
| T-0.1 | `git init`, `.gitignore`, `.editorconfig`, `.gitattributes`, README inicial, LICENSE, estrutura de pastas do monorepo | 04-architecture | — | ✅ (sem LICENSE: aguarda Q8) |
| T-0.2 | Solução .NET 10: host `Nexora.Api`, `BuildingBlocks`, projetos de módulo vazios, `Directory.Build.props` (nullable, analyzers, warnings como erro), `Directory.Packages.props` (versões centralizadas) | 04, ADR-001 | T-0.1 | ✅ |
| T-0.3 | Projetos de teste e `Nexora.TestKit`: unit, integração (Testcontainers Postgres + Respawn + WebApplicationFactory), arquitetura (NetArchTest) com uma regra real de fronteira | 14-testing, NFR-MNT-01 | T-0.2 | ✅ |
| T-0.4 | Docker Compose: Postgres 18, Mailpit, Aspire Dashboard, perfil opcional `oidc-mock`; `.env.example`; roles `nexora_owner`/`nexora_app`/`nexora_system` criados no init | 15-deployment, 05-data-model | T-0.1 | ✅ |
| T-0.5 | EF Core + Npgsql, um DbContext por módulo + `MigrationsDbContext` agregado em `Nexora.Migrations`, primeira migration (`infra.outbox_messages`), bundle de migrations, comando de seed vazio idempotente | 05, NFR-MIG-01/02/05 | T-0.2, T-0.4 | ✅ |
| T-0.6 | Pipeline HTTP base: ProblemDetails + catálogo de códigos, headers de segurança, forwarded headers restritos, OpenAPI nativo + Scalar (somente Development), health checks `live`/`ready` | 12-api-contracts, OBS-002, NFR-SEC-08 | T-0.5 | ✅ |
| T-0.7 | OpenTelemetry: traces, métricas, logs JSON correlacionados → OTLP (Aspire Dashboard); redator de dados sensíveis com teste | OBS-001, OBS-003 | T-0.6 | ✅ |
| T-0.8 | Frontend: Vite + React + TS estrito, HTTPS dev com proxy `/api`, Tailwind v4 + shadcn/ui, TanStack Router + Query, RHF + Zod, ESLint + Prettier, Vitest + RTL + MSW + axe, app shell vazio acessível | 17-ui-ux, ADR-006, D-004/D-005 | T-0.1 | ✅ |
| T-0.9 | Geração do cliente TS a partir do OpenAPI (openapi-typescript + openapi-fetch) e verificação de divergência | ADR-010, NFR-MNT-04 | T-0.6, T-0.8 | ✅ |
| T-0.10 | Playwright: projeto E2E contra o ambiente local, com um smoke test (`/health` + página inicial) | 14-testing | T-0.8 | ✅ |
| T-0.11 | GitHub Actions: build, format/lint, testes backend (com Postgres via Testcontainers), testes frontend, migrations do zero + "sem mudanças pendentes", contrato TS, E2E smoke, audit de dependências, secret scanning, relatório de testes ignorados | 14, 15, NFR-MNT-02/03, NFR-SEC-09/10 | T-0.3, T-0.5, T-0.9, T-0.10 | ✅ |
| T-0.12 | Outbox: worker com retry exponencial, dead-letter, propagação de trace; adaptador SMTP (Mailpit) e templates de e-mail pt-BR | ADR-007, NFR-AVL-02/03 | T-0.5, T-0.7 | 🚧 worker, retry, dead-letter, trace e SMTP prontos; templates pt-BR entram com o primeiro e-mail (T-1.5) |

## M1 — Identidade básica

| ID | Tarefa | Specs | Dep. | Status |
|---|---|---|---|---|
| T-1.1 | Infraestrutura de auditoria: tabela, `IAuditWriter` transacional, catálogo de ações, allowlist de metadados (sem consulta ainda) | AUD-001 | T-0.5 | ⏳ |
| T-1.2 | Schema `identity` (usuários, tokens, logins externos, sessões, refresh) + Identity configurado (PBKDF2 ≥ 210k, normalização de e-mail) | 05, AUTH README §5, ADR-002 | T-0.5 | ⏳ |
| T-1.3 | Antiforgery (`/auth/csrf`, header obrigatório em mutações) + teste global de CSRF | AUTH README §2.4, NFR-SEC-04 | T-0.6 | ⏳ |
| T-1.4 | Rate limiting: políticas nomeadas configuráveis, relógio injetável | AUTH-007.FR-01, §5 | T-0.6 | ⏳ |
| T-1.5 | Cadastro (API): política de senha + lista comum, respostas uniformes, conta pendente, outbox | AUTH-001 | T-1.1–T-1.4, T-0.12 | ⏳ |
| T-1.6 | Verificação de e-mail (API) + reenvio limitado + job de expurgo de pendentes | AUTH-002, AUTH-001.FR-08 | T-1.5 | ⏳ |
| T-1.7 | Emissão de sessão + access JWT (chave com `kid`) + cookies; login/logout/me; lockout | AUTH-003, AUTH-007.FR-02/03, AUTH-006.FR-01/02 | T-1.2, T-1.3 | ⏳ |
| T-1.8 | Esqueci/redefinir/trocar senha + revogação de sessões | AUTH-004 | T-1.7 | ⏳ |
| T-1.9 | UI: telas de cadastro, verificar e-mail, login, esqueci/redefinir senha; boot de sessão; guardas de rota | AUTH-001–004, 17-ui-ux | T-0.8, T-0.9, T-1.5–T-1.8 | ⏳ |
| T-1.10 | E2E: cadastro → Mailpit → verificação → login → logout; recuperação de senha | AUTH-001–004 | T-1.9 | ⏳ |

## M2 — Sessões

| ID | Tarefa | Specs | Dep. | Status |
|---|---|---|---|---|
| T-2.1 | Refresh com rotação condicional, janela de tolerância, detecção de reuso, limites de expiração e de sessões | AUTH-006.FR-03–07 | T-1.7 | ⏳ |
| T-2.2 | Validação de sessão por request com cache ≤ 30 s; revogação | AUTH-006.FR-08, D-010 | T-2.1 | ⏳ |
| T-2.3 | Interceptor da SPA (single-flight + Web Locks, 409, 401) + logout multi-aba | AUTH-006.FR-10, AUTH-003.FR-12 | T-2.1, T-1.9 | ⏳ |
| T-2.4 | Sessões e dispositivos: API + tela Perfil → Segurança | AUTH-008 | T-2.2 | ⏳ |
| T-2.5 | Métricas de autenticação + job de limpeza de tokens/sessões | AUTH-007.FR-06, AUTH-006.FR-12 | T-2.1, T-0.7 | ⏳ |
| T-2.6 | E2E: multi-aba, revogação de outro dispositivo, escopo do cookie de refresh | AUTH-006.AC-10/11, AUTH-008.AC-02 | T-2.3, T-2.4 | ⏳ |
| T-2.7 | Reautenticação recente: endpoint, `reauthenticated_at`, filtro `RequireRecentAuthentication`, diálogo na SPA, teste de arquitetura dos endpoints sensíveis | AUTH-010 | T-2.2 | ⏳ |

## M3 — Tenancy + RLS

| ID | Tarefa | Specs | Dep. | Status |
|---|---|---|---|---|
| T-3.0 | **Spike RLS** (tempo limitado): interceptor `set_config` por transação, role `nexora_app`, teste de vazamento no pool | ADR-003, TEN-002 | T-0.5 | ⏳ |
| T-3.1 | Schema `orgs` (organizações, memberships) + políticas RLS + caminhos cross-tenant explícitos | 05, TEN README | T-3.0 | ⏳ |
| T-3.2 | `ITenantContext`: resolução por rota + membership ativo; filtros globais; teste de arquitetura "toda entidade tenant tem filtro" | TEN-002 | T-3.1 | ⏳ |
| T-3.3 | **Harness de isolamento**: fixture com duas orgs e utilitário que exercita cada endpoint de tenant com usuário de outra org, `orgId` adulterado e membro suspenso/removido | TEN-002, 14-testing | T-3.2 | ⏳ |
| T-3.4 | **Harness de autorização**: enumeração de endpoints × papéis a partir dos metadados | AUTHZ-002 | T-3.2 | ⏳ |
| T-3.5 | Criar organização (slug, Owner, plano Free) + onboarding UI | TEN-001 | T-3.2 | ⏳ |
| T-3.6 | Trocar org ativa: listar minhas orgs, `lastActiveOrganizationId`, seletor na UI, rotas `/o/$orgSlug` | TEN-003 | T-3.5 | ⏳ |
| T-3.7 | Configurações da organização (API + UI) | TEN-004 | T-3.5, T-3.4 | ⏳ |
| T-3.8 | Dashboard inicial da org (resumo: membros, equipes, plano) | 17-ui-ux | T-3.6 | ⏳ |

## M4 — Membros e convites

| ID | Tarefa | Specs | Dep. | Status |
|---|---|---|---|---|
| T-4.1 | Convites: criar/reenviar/cancelar/listar, convite único pendente, verificação de limite com lock | MEM-001, BR-05–07 | T-3.3, T-3.4 | ⏳ |
| T-4.2 | Aceitar/recusar convite (todos os estados de erro) + fluxo cadastro a partir do convite | MEM-002, AUTH-001 A3 | T-4.1, T-1.6 | ⏳ |
| T-4.3 | Gerir membros: listar (cursor), mudar papel, suspender, reativar, remover | MEM-003 | T-4.1 | ⏳ |
| T-4.4 | Invariante do Owner + transferência de propriedade, com testes de concorrência | MEM-004, BR-01/02 | T-4.3 | ⏳ |
| T-4.5 | Sair da organização | MEM-005 | T-4.4 | ⏳ |
| T-4.6 | UI de membros e convites (tabela responsiva, diálogos de confirmação, estados) | MEM-001–005, 17-ui-ux | T-4.1–T-4.5 | ⏳ |
| T-4.7 | E2E: convidar → aceitar (com e sem conta) → mudar papel → remover | MEM-* | T-4.6 | ⏳ |

## M5 — Autorização completa

| ID | Tarefa | Specs | Dep. | Status |
|---|---|---|---|---|
| T-5.1 | Matriz de permissões em código + policies por permissão + handlers resource-based | AUTHZ-001, AUTHZ-002 | T-3.4 | ⏳ |
| T-5.2 | Endpoint de permissões efetivas do usuário na org + UI condicional + tela "Papéis e permissões" (somente leitura) | AUTHZ-003 | T-5.1 | ⏳ |
| T-5.3 | Teste completo endpoints × papéis × resultado esperado (gera relatório da matriz) | AUTHZ-002 | T-5.1 | ⏳ |

## M6 — Equipes

| ID | Tarefa | Specs | Dep. | Status |
|---|---|---|---|---|
| T-6.1 | Equipes: CRUD com limite de plano | TEAM-001 | T-5.1 | ⏳ |
| T-6.2 | Membros de equipe e líderes; escopo do Manager | TEAM-002 | T-6.1 | ⏳ |
| T-6.3 | UI de equipes + E2E | TEAM-001/002 | T-6.2 | ⏳ |

## M7 — Auditoria

| ID | Tarefa | Specs | Dep. | Status |
|---|---|---|---|---|
| T-7.1 | Verificação de cobertura: teste que garante evento de auditoria para cada comando de escrita | AUD-001 | T-6.2 | ⏳ |
| T-7.2 | Consulta paginada/filtrável (org e "minha atividade de segurança") | AUD-002 | T-1.1, T-5.1 | ⏳ |
| T-7.3 | Retenção por plano (job) | AUD-003 | T-7.2 | ⏳ |
| T-7.4 | UI de auditoria + E2E | AUD-002 | T-7.2 | ⏳ |

## M8 — Planos e billing

| ID | Tarefa | Specs | Dep. | Status |
|---|---|---|---|---|
| T-8.1 | Planos e limites em tabela; serviço de verificação seguro sob concorrência; comportamento de downgrade | BIL-001 | T-4.1, T-6.1 | ⏳ |
| T-8.2 | Abstração do provedor de pagamento | BIL-002 | T-8.1 | ⏳ |
| T-8.3 | Webhooks: assinatura, tolerância de timestamp, idempotência, eventos fora de ordem | BIL-003 | T-8.2 | ⏳ |
| T-8.4 | Adaptador de dev: checkout simulado identificado + simulador de webhook assinado | BIL-004 | T-8.3 | ⏳ |
| T-8.5 | UI de plano e uso + E2E de upgrade/downgrade | BIL-001–004 | T-8.4 | ⏳ |

## M9 — Login Google

| ID | Tarefa | Specs | Dep. | Status |
|---|---|---|---|---|
| T-9.1 | IdP OIDC fake para testes | AUTH-005, ADR-002 | T-0.3 | ⏳ |
| T-9.2 | Handler OIDC + endpoint `complete`, resolução/vinculação de conta, flag, desvinculação, `intent=reauth` | AUTH-005, AUTH-010.FR-03 | T-9.1, T-2.1, T-2.7 | ⏳ |
| T-9.3 | UI (botão, erros, vincular/desvincular em Segurança) + guia de configuração manual do Google | AUTH-005 | T-9.2 | ⏳ |

## M10 — LGPD

| ID | Tarefa | Specs | Dep. | Status |
|---|---|---|---|---|
| T-10.1 | Inventário de dados pessoais revisado contra o schema real | PRIV-001 | T-8.1 | ⏳ |
| T-10.2 | Exportação de dados do titular | PRIV-002 | T-10.1 | ⏳ |
| T-10.3 | Exclusão de conta com anonimização e bloqueio do único Owner | PRIV-003, BR-15 | T-4.4 | ⏳ |
| T-10.4 | Exclusão de organização com carência e expurgo | TEN-005, BR-17 | T-10.3 | ⏳ |

## M11 — Release local

| ID | Tarefa | Specs | Dep. | Status |
|---|---|---|---|---|
| T-11.1 | Dados de demonstração (comando) e dataset de performance | 05, NFR-PERF-01 | todas de M1–M10 | ⏳ |
| T-11.2 | Teste de carga de referência (k6) e correção de gargalos | NFR-PERF | T-11.1 | ⏳ |
| T-11.3 | Auditoria de acessibilidade completa e responsividade | NFR-A11Y, 17 | M1–M10 | ⏳ |
| T-11.4 | Checklist ASVS L2 + revisão de segurança + `dotnet list package --vulnerable`/`npm audit` limpos | NFR-SEC-12, 14 | M1–M10 | ⏳ |
| T-11.5 | Modo Compose completo (API servindo a SPA), runbook de operação local, backup/restore testado | 15-deployment, NFR-AVL-04 | M1–M10 | ⏳ |
| T-11.6 | README validado do zero numa máquina limpa (CI) + guia opcional de deploy em nuvem | NFR-ENV-01, D-003 | T-11.5 | ⏳ |
