# TEST-000 — Estratégia de testes

| Campo | Valor |
|---|---|
| ID | TEST-000 |
| Status | Em revisão |
| Última revisão | 2026-12-15 |

Regra central (Definição de Pronto): **nenhuma funcionalidade está concluída sem testes automatizados relevantes e passando**, cobrindo os critérios de aceite da spec, autorização e isolamento.

## 1. Pirâmide e responsabilidades

```mermaid
flowchart TB
    E2E["E2E (Playwright) — jornadas críticas, multi-aba, a11y de páginas<br/>~30–50 testes"]
    API["Integração/API (WebApplicationFactory + PostgreSQL real) — contratos, autorização, isolamento, concorrência, migrations<br/>maior volume de valor"]
    COMP["Componentes/hooks (Vitest + RTL + MSW) — formulários, estados, a11y de componentes"]
    UNIT["Unitários (.NET e TS) — regras de domínio, cálculos, validadores, máquinas de estado"]
    E2E --- API --- COMP --- UNIT
```

| Camada | Ferramentas | O que cobre | Não cobre |
|---|---|---|---|
| Unitário backend | xUnit v3, Shouldly | Agregados, invariantes (último Owner, máquinas de estado), validadores, cálculos (expiração, retenção, limites), funções puras de autenticação (classificação de refresh, resolução de conta externa) | Banco, HTTP |
| Arquitetura | NetArchTest (ou ArchUnitNET) | Fronteiras de módulo, camadas, entidades tenant-scoped com filtro, endpoints com autorização | — |
| Integração backend | Testcontainers (`postgres:18`), Respawn, `WebApplicationFactory`, `TimeProvider` falso, exportadores OTel em memória, SMTP fake (captura em memória) | Endpoints ponta a ponta com banco real, RLS, migrations, concorrência, idempotência, outbox, jobs, contratos de erro | Navegador |
| Unitário/componente frontend | Vitest, React Testing Library, `@testing-library/user-event`, MSW, `vitest-axe` | Componentes, hooks, utilitários (returnUrl, destino pós-login), formulários (RHF + Zod), interceptor de refresh, estados loading/empty/erro | Backend real |
| Integração frontend ↔ API | Vitest + MSW com handlers **gerados a partir dos tipos OpenAPI** | Mapeamento de erros `code` → UI, paginação, If-Match | — |
| E2E | Playwright (Chromium obrigatório; Firefox e WebKit no job noturno/manual), `@axe-core/playwright` | Jornadas F-01…F-15 críticas contra a stack real (compose), Mailpit para e-mails, adaptador de pagamento dev | Casos combinatórios (ficam na integração) |

**Proibido:** banco em memória (EF InMemory/SQLite) como substituto de testes de integração; dependência de serviços externos reais (Google, SMTP real, provedor de pagamento) na suíte padrão (NFR-ENV-03).

## 2. Cenários de segurança obrigatórios

| # | Cenário | Specs / casos | Camada |
|---|---|---|---|
| S1 | Usuário de uma org consultando, alterando ou excluindo recurso de outra | TEN-002 (suíte de isolamento parametrizada por endpoint), AUD-002.AC-04/05, AUTH-008.AC-03 | Integração |
| S2 | Usuário sem papel/permissão executando operação administrativa | AUTHZ-002 (matriz papel × endpoint gerada da matriz AUTHZ-001), BIL-002.AC-07, AUD-002.AC-03 | Integração |
| S3 | Alterar `tenant_id`/`organizationId` no request (rota, corpo, query) | TEN-002, API-000.AC-06 | Integração |
| S4 | Token expirado, inválido ou revogado | AUTH-006.AC-01/08/09, AUTH-003.AC-05, AUTH-008.AC-02, PRIV-003.AC-04 | Integração + E2E |
| S5 | Reutilização de refresh token | AUTH-006.AC-03/04/05 | Integração |
| S6 | Convite expirado, cancelado ou já utilizado | MEM-002 | Integração + E2E |
| S7 | Remoção do último proprietário | MEM-004, MEM-005, PRIV-003.AC-01/08 | Unit + Integração (concorrência) |
| S8 | Webhook inválido ou duplicado | BIL-003.AC-02/03/04/09 | Integração |

### 2.1 Suíte de isolamento (TEN-002)
- Gerada a partir do catálogo de endpoints (OpenAPI): para cada rota `/orgs/{orgId}/…`, o teste cria OrgA e OrgB com dados, autentica um usuário só da OrgA e verifica: (a) rota com `orgId` da OrgB → 404; (b) recurso da OrgB referenciado por id na rota da OrgA → 404; (c) `organizationId` da OrgB no corpo/query → ignorado.
- Rodada duas vezes: com isolamento da aplicação ativo e com os **query filters desligados** no host de teste (prova o RLS, D-002).
- Um teste meta falha se surgir uma rota de tenant não coberta.

### 2.2 Matriz de autorização (AUTHZ-002)
Teste parametrizado papel × endpoint gerado da matriz da AUTHZ-001 (fonte única em código), verificando 2xx/403 esperados.

## 3. Determinismo
| Regra | Como |
|---|---|
| Tempo | `TimeProvider` injetado; `FakeTimeProvider` nos testes; proibido `DateTime.UtcNow` no código de produção (analisador) |
| Aleatoriedade | Geradores de token/ID por interface; implementação determinística disponível nos testes quando o valor importa |
| Banco | Container por execução de suíte, Respawn entre testes, dados criados por builders (nada de dependência de ordem) |
| Concorrência | Testes paralelos usam barreiras (`Barrier`/`TaskCompletionSource`) para disparo simultâneo real; resultado verificado por invariantes, não por ordem |
| E-mail | Captura em memória (integração) e Mailpit (E2E) com API de consulta |
| E2E | Dados semeados via API/fixtures por teste, seletores por papel/rótulo acessível (`getByRole`, `getByLabel`), sem `waitForTimeout`; `expect.poll` para efeitos assíncronos (webhook, e-mail) |
| Rede | MSW com `onUnhandledRequest: 'error'` no frontend |
| Flakiness | Retries só no E2E em CI (máx. 2) e relatados; teste com retry bem-sucedido aparece como *flaky* no relatório |

## 4. Dados de teste
- **Builders** fluentes por agregado (`UserBuilder`, `OrganizationBuilder`, `MembershipBuilder`, `InvitationBuilder`, `TeamBuilder`, `SubscriptionBuilder`) e cenários compostos (`Scenario.TwoOrgsWithAdmins()`).
- Senhas de teste fora da lista de senhas comuns; valores canário (OBS-003).
- Seed de desenvolvimento e dados de demonstração **não** são usados pelos testes (15-deployment).

## 5. Acessibilidade
- Componentes: `vitest-axe` em cada formulário/diálogo.
- E2E: `@axe-core/playwright` nas páginas dos fluxos críticos; falha em violações *serious*/*critical* (NFR-A11Y-01).
- Testes de teclado: navegação por Tab, Esc fecha diálogo e devolve foco, foco no primeiro erro.

## 6. Performance (não bloqueante)
- Dataset de referência gerado por comando (`seed --perf`), cenários k6 para listas de membros e auditoria (NFR-PERF-01). Executado sob demanda; resultado registrado.
- Bloqueantes: contagem de comandos SQL por request (N+1) e verificação de uso de índice via `EXPLAIN` nos endpoints de lista críticos.

## 7. Migrations
- CI aplica todas as migrations do zero em PostgreSQL real e verifica `dotnet ef migrations has-pending-model-changes` (NFR-MIG-02).
- Teste de RLS/grants: conecta com o role da aplicação e verifica políticas e permissões (NFR-MIG-04).
- Teste de upgrade: aplica migrations até N-1, insere dados representativos, aplica N, verifica dados (para migrations com transformação de dados).

## 8. Checklist OWASP ASVS 5.0 nível 2 (esqueleto)
Mantido em `specs/14-testing/asvs-checklist.md` (criado na Fase G) com cada requisito aplicável → spec/teste que o cobre ou justificativa de N/A. Capítulos priorizados: V6 Autenticação, V7 Sessão, V8 Autorização, V2 Validação, V11 Criptografia, V16 Logging de segurança, V3 Segurança de frontend (cookies, CSP), V10 OAuth/OIDC (cliente).

## 9. Gates de CI
| Gate | Falha quando |
|---|---|
| Build | Qualquer projeto não compila; warnings de analisadores (warnings como erro) |
| Formatação/lint | `dotnet format --verify-no-changes`, ESLint, Prettier `--check`, `tsc --noEmit` |
| Testes backend | Qualquer falha em unit/arquitetura/integração |
| Testes frontend | Qualquer falha em Vitest |
| E2E | Qualquer falha em Playwright (Chromium) contra a stack do compose |
| Contratos | OpenAPI/tipos TS divergentes; quebra de contrato (API-000 §10) |
| Migrations | Migration não aplica do zero; modelo com mudanças pendentes |
| Segurança | `dotnet list package --vulnerable --include-transitive` e `npm audit --audit-level=high` com achados não justificados; secret scanning (gitleaks) |
| Testes ignorados | Script lista todos os testes com `Skip`/`.skip`/`test.fixme`; cada um exige referência a issue no motivo (`Skip = "#123 …"`), senão falha; contagem publicada no resumo do job |
| Cobertura (informativa) | Relatório publicado; sem meta numérica bloqueante no R1 (a DoD exige cobertura dos ACs, não percentual) |

## 10. Rastreabilidade
- Testes referenciam o AC no nome ou atributo: `[Trait("AC", "AUTH-006.AC-03")]` no xUnit; `test('AUTH-006.AC-11 …')` no Playwright/Vitest.
- Script de CI gera relatório AC → testes a partir dos traits/nomes e acusa ACs de specs "Em implementação"/"Concluída" sem teste (alimenta `traceability.md`).

## 11. Critérios de aceite
- **TEST-000.AC-01** — A suíte padrão roda sem rede externa (CI com egress bloqueado para domínios externos no job de testes, exceto registries).
- **TEST-000.AC-02** — A suíte de isolamento cobre 100% das rotas de tenant e passa com e sem query filters.
- **TEST-000.AC-03** — Um teste com `Skip` sem referência a issue faz o CI falhar.
- **TEST-000.AC-04** — Relatório AC → teste é gerado e publicado como artefato do CI.
- **TEST-000.AC-05** — Duas execuções consecutivas da suíte completa produzem o mesmo resultado (verificação periódica de flakiness).
