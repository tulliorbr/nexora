# Matriz de rastreabilidade

Requisito → spec → tarefa → implementação → teste. As colunas **Implementação** e **Teste(s)** são preenchidas na Fase F, com caminhos de arquivo e nomes de teste. Uma linha só fica ✅ quando a Definição de Pronto é atendida: spec, implementação e testes passando, autorização e isolamento verificados, docs atualizadas e pipeline verde.

Legenda: 📝 spec em revisão · ✔️ spec aprovada · 🚧 em implementação · ✅ concluído

## 1. Requisitos funcionais

| Requisito | Spec | Nº de AC | Tarefa(s) | Implementação | Teste(s) | Status |
|---|---|:-:|---|---|---|---|
| RF-01 | AUTH-001 | 11 | T-1.5, T-1.9, T-1.10 | — | — | 📝 |
| RF-01 | AUTH-002 | 9 | T-1.6, T-1.9, T-1.10 | — | — | 📝 |
| RF-02 | AUTH-003 | 11 | T-1.7, T-1.9, T-1.10, T-2.3 | — | — | 📝 |
| RF-03 | AUTH-004 | 10 | T-1.8, T-1.9, T-1.10 | — | — | 📝 |
| RF-04 | AUTH-005 | 10 | T-9.1, T-9.2, T-9.3 | — | — | 📝 |
| RF-05 | AUTH-006 | 12 | T-1.7, T-2.1, T-2.2, T-2.3, T-2.5, T-2.6 | — | — | 📝 |
| RF-06 | AUTH-007 | 9 | T-1.4, T-1.7, T-2.5 | — | — | 📝 |
| RF-07 | AUTH-008 | 7 | T-2.4, T-2.6 | — | — | 📝 |
| RF-05 | AUTH-010 | 7 | T-2.7 | — | — | 📝 |
| RF-08 | TEN-001 | 10 | T-3.5 | — | — | 📝 |
| RF-09 | TEN-002 | 15 | T-3.0, T-3.1, T-3.2, T-3.3 | — | — | 📝 |
| RF-10 | TEN-003 | 9 | T-3.6 | — | — | 📝 |
| RF-11 | TEN-004 | 9 | T-3.7 | — | — | 📝 |
| RF-12 | TEN-005 | 10 | T-10.4 | — | — | 📝 |
| RF-13 | MEM-001 | 13 | T-4.1, T-4.6, T-4.7 | — | — | 📝 |
| RF-13 | MEM-002 | 16 | T-4.2, T-4.6, T-4.7 | — | — | 📝 |
| RF-14 | MEM-003 | 12 | T-4.3, T-4.6 | — | — | 📝 |
| RF-15 | MEM-004 | 10 | T-4.4 | — | — | 📝 |
| RF-16 | MEM-005 | 7 | T-4.5 | — | — | 📝 |
| RF-17 | TEAM-001 | 9 | T-6.1, T-6.3 | — | — | 📝 |
| RF-17 | TEAM-002 | 10 | T-6.2, T-6.3 | — | — | 📝 |
| RF-18 | AUTHZ-001 | 5 | T-5.1 | — | — | 📝 |
| RF-18 | AUTHZ-002 | 10 | T-3.4, T-5.1, T-5.3 | — | — | 📝 |
| RF-19 | AUTHZ-003 | 8 | T-5.2 | — | — | 📝 |
| RF-20 | AUD-001 | 10 | T-1.1, T-7.1 | — | — | 📝 |
| RF-21 | AUD-002 | 11 | T-7.2, T-7.4 | — | — | 📝 |
| RF-22 | AUD-003 | 8 | T-7.3 | — | — | 📝 |
| RF-23 | BIL-001 | 10 | T-8.1, T-8.5 | — | — | 📝 |
| RF-24 | BIL-002 | 10 | T-8.2, T-8.5 | — | — | 📝 |
| RF-25 | BIL-003 | 10 | T-8.3 | — | — | 📝 |
| RF-24 | BIL-004 | 7 | T-8.4, T-8.5 | — | — | 📝 |
| RF-26 | PRIV-002 | 8 | T-10.2 | — | — | 📝 |
| RF-27 | PRIV-003 | 10 | T-10.3 | — | — | 📝 |
| — (inventário) | PRIV-001 | 4 | T-10.1 | — | — | 📝 |
| RF-28 | OBS-001 | 10 | T-0.7, T-2.5 | — | — | 📝 |
| RF-28 | OBS-002 | 6 | T-0.6 | `Nexora.Api/Health/*`, `Hosting/Pipeline.cs` | `HostingTests` | 🚧 |
| NFR-OBS-04 | OBS-003 | 6 | T-0.7 | — | — | 📝 |

## 2. Specs transversais

| Spec | Nº de AC | Tarefa(s) | Status |
|---|:-:|---|---|
| API-000 (contratos REST) | 9 | T-0.6, T-0.9 | 📝 |
| TEST-000 (estratégia de testes) | 5 | T-0.3, T-0.10, T-0.11, T-3.3, T-3.4 | 📝 |
| DEP-000 (ambiente local, CI) | 8 | T-0.4, T-0.11, T-11.5, T-11.6 | 📝 |
| UX-001…004 (UI/UX) | 10 | T-0.8, T-1.9, T-3.6, T-3.8, T-4.6, T-11.3 | 📝 |
| ARCH-000, DATA-000, ADR-001…010 | — | M0 (T-0.1–T-0.12), T-3.0/T-3.1 | 📝 |

## 3. Requisitos não funcionais → onde são verificados

| Grupo | Verificação principal | Tarefa(s) |
|---|---|---|
| NFR-SEC | Suítes de isolamento (T-3.3), autorização (T-3.4/T-5.3), sessão (M2), CSRF global (T-1.3), headers (T-0.6), scanning (T-0.11), ASVS (T-11.4) | ver colunas |
| NFR-CON | Testes de concorrência e idempotência por spec; rollback de transação com auditoria/outbox (T-1.1, T-0.12) | T-1.1, T-4.4, T-8.1, T-2.1 |
| NFR-PERF | Contagem de SQL por request; k6 de referência | T-11.1, T-11.2 |
| NFR-A11Y | axe em componentes e E2E; teclado | T-0.8, T-11.3 |
| NFR-AVL | Outbox com retry/dead-letter; restart; backup/restore | T-0.12, T-11.5 |
| NFR-OBS | Exportadores em memória; varredura de logs | T-0.7, T-2.5 |
| NFR-MNT | NetArchTest, lint, contrato TS, relatório de testes ignorados | T-0.3, T-0.9, T-0.11 |
| NFR-MIG | Migrations do zero no CI; testes de RLS | T-0.5, T-0.11, T-3.1 |
| NFR-PRIV | Jobs de retenção; exportação; exclusão | T-2.5, T-7.3, M10 |
| NFR-ENV | README validado no CI; HTTPS local | T-0.4, T-0.8, T-11.6 |

## 4. Cenários de segurança obrigatórios → cobertura

(Fonte: TEST-000 §S1–S8.)

| Cenário | Specs / critérios | Tarefa |
|---|---|---|
| S1 — Usuário de uma org consultando/alterando/excluindo recurso de outra | TEN-002.AC-01–03 (suíte parametrizada por endpoint), AUD-002.AC-04/05, AUTH-008.AC-03 | T-3.3 |
| S2 — Usuário sem permissão executando operação administrativa | AUTHZ-002 (matriz papel × endpoint), BIL-002.AC-07, AUD-002.AC-03 | T-3.4, T-5.3 |
| S3 — Alterar `tenant_id`/`organizationId` no request | TEN-002, API-000.AC-06 | T-3.3 |
| S4 — Token expirado, inválido ou revogado | AUTH-006.AC-01/08/09, AUTH-003.AC-05, AUTH-008.AC-02, PRIV-003.AC-04 | T-2.1, T-2.2 |
| S5 — Reutilização de refresh token | AUTH-006.AC-03/04/05 | T-2.1 |
| S6 — Convite expirado, cancelado ou já utilizado | MEM-002 | T-4.2 |
| S7 — Remoção do último proprietário | MEM-004, MEM-005, PRIV-003.AC-01/08 | T-4.4, T-4.5, T-10.3 |
| S8 — Webhook inválido ou duplicado | BIL-003.AC-02/03/04/09 | T-8.3 |

## Fundação (M0) — implementação e testes

Status 🚧 até a spec ser aprovada e o pipeline rodar verde no GitHub (o CI ainda não executou: não há remoto).

| Item | Implementação | Teste(s) |
|---|---|---|
| ProblemDetails + `code` + `traceId` (API-000) | `BuildingBlocks/Http/ProblemDetailsMapping.cs` | `ProblemDetailsMappingTests`, `HostingTests`, E2E `smoke.spec.ts` |
| Headers de segurança (NFR-SEC-08) | `BuildingBlocks/Http/SecurityHeadersMiddleware.cs` | `HostingTests` |
| Health `live`/`ready` (OBS-002) | `Nexora.Api/Health/*` | `HostingTests`, E2E smoke |
| Migrations versionadas + roles sem BYPASSRLS (DATA-000, NFR-MIG) | `Nexora.Migrations`, `infra/postgres/init/01-roles.sh` | `MigrationsTests`, `DatabaseRolesTests` |
| Outbox transacional (ADR-007) | `BuildingBlocks/Outbox/*`, `Notifications/Infrastructure/Email/*` | `OutboxTests`, `OutboxProcessingTests`, `EmailOutboxHandlerTests` |
| Redação de dados sensíveis (OBS-003) | `BuildingBlocks/Security/SensitiveDataRedactor.cs` | `SensitiveDataRedactorTests` |
| Fronteiras de módulo (NFR-MNT-01) | estrutura `src/Modules/*` | `ModuleBoundaryTests` |
| Contrato OpenAPI + cliente TS (ADR-010, NFR-MNT-04) | `contracts/openapi.json`, `frontend/src/shared/api/*` | `OpenApiContractTests`, `npm run api:check`, `client.test.ts` |
| App shell acessível (UX-001, NFR-A11Y) | `frontend/src/app/*`, `src/routes/*` | `app-shell.test.tsx`, `api-status.test.tsx`, E2E axe |
| CI (DEP-000, NFR-MNT-02/03, NFR-SEC-09/10) | `.github/workflows/ci.yml`, `scripts/ci/check-skipped-tests.py` | validado localmente passo a passo |
