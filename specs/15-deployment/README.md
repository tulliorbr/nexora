# DEP-000 — Ambiente local, CI e deploy

| Campo | Valor |
|---|---|
| ID | DEP-000 |
| Status | Em revisão |
| Última revisão | 2026-12-15 |
| Decisões | D-003 (somente local), D-004 (mesma origem), D-005 (HTTPS local) |

## 1. Escopo
O R1 é desenvolvido e executado **localmente** (D-003). Esta spec define o ambiente local reproduzível, segredos, migrations, seed, backup/restore e CI. Deploy em nuvem é uma seção **opcional e futura** (§9).

## 2. Estrutura do monorepo (P-01)
```
nexora/
  backend/            solução .NET (src/, tests/, openapi/)
  frontend/           app Vite + React + TS
  infra/
    compose/          docker-compose.yml, compose.override exemplos, .env.example
    scripts/          dev-certs, backup, restore, seed
  specs/
  .github/workflows/
  README.md
```

## 3. Pré-requisitos (NFR-ENV-01)
| Ferramenta | Versão |
|---|---|
| Docker Desktop (Compose v2) | atual |
| .NET SDK | 10.0.x (fixado em `global.json`) |
| Node.js | 24 LTS (fixado em `.nvmrc` / `engines`), npm |
| (opcional) Playwright browsers | instalados via `npx playwright install` |

## 4. Modos de execução

### 4.1 Modo desenvolvimento (hot reload)
```mermaid
flowchart LR
    B[Navegador<br/>https://localhost:5173] --> V[Vite dev server HTTPS<br/>proxy /api → 7443]
    V -->|/api/*| K[Kestrel API<br/>https://localhost:7443<br/>dotnet watch]
    K --> PG[(Postgres 18<br/>compose :5432)]
    K --> MP[Mailpit SMTP :1025<br/>UI :8025]
    K --> AD[Aspire Dashboard<br/>OTLP :4317 · UI :18888]
```
- `docker compose -f infra/compose/docker-compose.yml up -d postgres mailpit aspire-dashboard`
- `dotnet run` (ou `dotnet watch`) em `backend/src/Nexora.Api` → aplica migrations automaticamente **apenas** em Development (conveniência; NFR-MIG-01 proíbe fora de dev).
- `npm run dev` em `frontend/` → Vite com HTTPS usando o certificado de desenvolvimento exportado (§5) e proxy `/api` → `https://localhost:7443` (`secure: false` não é necessário pois o cert é confiável; `changeOrigin: false` para preservar o `Host`).
- Cookies `__Host-`/`Secure` funcionam porque a origem do navegador é `https://localhost:5173` (mesma origem para SPA e `/api`).

### 4.2 Modo compose completo (próximo de produção)
- `docker compose --profile full up --build`
- Serviços: `postgres`, `mailpit`, `aspire-dashboard`, `migrator` (executa o **bundle de migrations** `efbundle` e termina), `api` (imagem multi-stage: build do frontend → `wwwroot`; API serve a SPA com fallback para `index.html` e `/api/**` para os endpoints) em `https://localhost:8443`.
- `api` depende de `migrator` (`service_completed_successfully`) e de `postgres` (`service_healthy`).
- Usado pelo E2E no CI e para demonstrações.

### 4.3 Serviços do compose
| Serviço | Imagem | Portas (host) | Healthcheck | Perfil |
|---|---|---|---|---|
| `postgres` | `postgres:18` | 5432 | `pg_isready` | padrão |
| `mailpit` | `axllent/mailpit` | 1025 (SMTP), 8025 (UI/API) | HTTP `/livez` | padrão |
| `aspire-dashboard` | `mcr.microsoft.com/dotnet/aspire-dashboard` | 18888 (UI), 4317 (OTLP) | — | padrão |
| `migrator` | build local | — | sai com código 0 | `full` |
| `api` | build local | 8443 | `/health/ready` | `full` |

Todas as portas publicadas em `127.0.0.1` (não em `0.0.0.0`). Volume nomeado `pgdata` para o Postgres. Versões de imagem fixadas por tag (e digest no CI).

### 4.4 Bancos e roles
Script de inicialização do container cria:
- banco `nexora` (dev) e `nexora_test` não é necessário (Testcontainers cria o próprio);
- role `nexora_owner` (dono do schema, usado **apenas** pelo migrator);
- role `nexora_app` (sem `BYPASSRLS`, sem ownership; usado pela API — D-002);
- role `nexora_system` (jobs de retenção/anonimização, AUD-003/PRIV-003).
Grants e políticas RLS são versionados em migrations (NFR-MIG-04); o script do container só cria roles e banco.

## 5. HTTPS local no Windows (D-005)
1. `dotnet dev-certs https --trust` (uma vez por máquina).
2. `dotnet dev-certs https -ep infra/certs/localhost.pfx -p <senha>` e/ou exportar PEM (`--format Pem`) para o Vite (`infra/certs/` está no `.gitignore`).
3. Script `infra/scripts/dev-certs.ps1` (e `.sh`) automatiza 1–2 e grava a senha em user-secrets/.env local.
4. O container `api` monta o `.pfx` via volume somente leitura; caminho/senha por variáveis de ambiente.
5. Playwright: usa o cert confiável no host; no CI (Linux) o script gera o cert e o job usa `ignoreHTTPSErrors: true` **apenas** no projeto de E2E (documentado).

## 6. Configuração e segredos (NFR-SEC-09)
| Item | Onde (dev) | Commitado? |
|---|---|---|
| Connection strings | `appsettings.Development.json` com placeholders + **user-secrets** | Só placeholders |
| Chave de assinatura JWT (`kid` + material) | user-secrets / `.env` gerado pelo script `init-secrets` | Não |
| Chave HMAC de cursores | user-secrets / `.env` | Não |
| Segredo do webhook dev | user-secrets / `.env` | Não |
| Google OAuth client id/secret | user-secrets (opcional; sem eles a flag fica desligada, AUTH-005.FR-09) | Não |
| Senhas dos roles do Postgres | `.env` (compose) | Não; `.env.example` sim |
| Senha do cert dev | `.env` | Não |

- `infra/compose/.env.example` documenta todas as variáveis; `.env` está no `.gitignore`.
- Script `infra/scripts/init-secrets.(ps1|sh)` gera valores aleatórios fortes na primeira execução.
- Configuração por ambiente: `Development`, `Test` (hosts de teste), `Production` (reservado; validação de configuração na inicialização falha se faltar segredo obrigatório ou se valores de dev estiverem presentes, ex.: `Billing:Provider=dev`).
- Opções validadas com `ValidateOnStart()`.

## 7. Migrations, seed e dados de demonstração
| Ação | Comando | Observações |
|---|---|---|
| Criar migration | `dotnet ef migrations add <Nome> -p src/Nexora.Infrastructure…` (projeto definido na Fase C) | Revisar SQL gerado; RLS/grants em SQL explícito na migration |
| Aplicar (dev) | automático no startup em Development, ou `dotnet ef database update` | |
| Bundle | `dotnet ef migrations bundle --self-contained -o efbundle` | Executado pelo serviço `migrator`; mesmo artefato usado em deploy futuro |
| Script idempotente | `dotnet ef migrations script --idempotent` | Para revisão/auditoria |
| Seed de desenvolvimento | `dotnet run --project src/Nexora.Api -- seed` | Idempotente: planos (já via migration), usuário `dev@nexora.local` verificado + org "Nexora Dev" |
| Dados de demonstração | `… -- seed --demo` | 3 orgs, ~40 usuários fictícios (domínio `@example.com`), equipes, convites em vários estados, eventos de auditoria; senha comum documentada; **recusa executar** fora de Development |
| Dataset de performance | `… -- seed --perf` | 10 mil membros, 1 milhão de eventos (NFR-PERF-01) |
| Resetar banco local | `infra/scripts/reset-db.(ps1|sh)` | Derruba volume e recria |

## 8. Backup e restore local (NFR-AVL-04)
- Backup: `infra/scripts/backup.(ps1|sh)` → `docker compose exec postgres pg_dump -U nexora_owner -Fc nexora > backups/nexora-<timestamp>.dump` (`backups/` no `.gitignore`).
- Restore: `infra/scripts/restore.(ps1|sh) <arquivo>` → recria o banco e executa `pg_restore --clean --if-exists`; depois roda o migrator para garantir o schema atual.
- Teste de restore: procedimento executado uma vez por release (checklist da Fase H), registrando data e resultado.

## 9. CI (GitHub Actions)
Workflows (detalhe na Fase E):
| Workflow | Gatilho | Jobs |
|---|---|---|
| `ci.yml` | push/PR | `backend` (restore, format check, build com warnings como erro, unit + arquitetura + integração com Testcontainers), `frontend` (npm ci, lint, typecheck, Vitest, build, verificação de tamanho), `contracts` (OpenAPI/TS drift, breaking changes), `migrations` (aplicar do zero, pending model changes), `e2e` (compose `full` + Playwright Chromium; artefatos: relatório, traces, vídeos em falha), `security` (vulnerabilidades .NET/npm, gitleaks), `skipped-tests` (lista e valida skips) |
| `nightly.yml` | agendado | E2E em Firefox e WebKit, verificação de flakiness (suíte 2×) |
| Dependabot | semanal | NuGet, npm, GitHub Actions, imagens Docker |

- Cache de NuGet/npm; versões de actions fixadas por SHA.
- Todos os jobs obrigatórios configurados como *required checks* quando houver repositório remoto.
- Observação: o repositório ainda não existe (será criado na Fase E); a visibilidade (público/privado) afeta apenas minutos de CI (Q8 pendente).

## 10. Deploy em nuvem (opcional, futuro)
Não faz parte do R1 (D-003). Quando/se houver decisão:
- Requisitos prévios: domínio próprio (mesma origem, RP ID de passkeys futuras), SMTP transacional com SPF/DKIM, segredos em gerenciador do provedor, HSTS.
- Mesma imagem `api` (SPA embutida) + `efbundle` executado como passo de release antes de trocar a versão.
- Opções gratuitas avaliadas no Discovery (DISC-000 §6.13): Render/Koyeb (aplicação; hibernação e cold start), Neon/Supabase (Postgres; autosuspend/pausa por inatividade, armazenamento pequeno), Resend/Brevo (e-mail; cotas), Grafana Cloud Free (OTLP; retenção limitada).
- **As ofertas gratuitas mudam com frequência: revalidar limites, termos e disponibilidade antes de qualquer compromisso.**
- Pontos de atenção: rate limiting e cache de sessão em memória pressupõem **instância única** — escalar horizontalmente exige Redis (AUTH-006 §14, AUTH-007 §5); jobs agendados precisam de lock consultivo (já especificado).

## 11. Runbook local (resumo)
| Situação | Ação |
|---|---|
| API não sobe: `/health/ready` 503 | Ver `docker compose ps`; Postgres saudável? Migrations aplicadas (`migrator` logs)? |
| E-mails não chegam | Abrir Mailpit `http://localhost:8025`; ver `nexora.outbox.dead_letter` no Aspire Dashboard |
| Webhook dev falhando | Logs com `webhook.rejected`; conferir segredo em user-secrets; reprocessar: `… -- billing reprocess-failed` (BIL-003.FR-12) |
| Cookies não persistem no navegador | Confirmar acesso por `https://localhost:5173` (não `http`, não IP); cert confiável |
| Resetar ambiente | `reset-db` + `seed` |

## 12. Critérios de aceite
- **DEP-000.AC-01** — Em uma máquina limpa com os pré-requisitos, seguir o README (init-secrets, dev-certs, compose, run) leva a aplicação funcional em `https://localhost:5173` sem passos não documentados (validado pelo job de CI que executa o caminho do modo compose completo).
- **DEP-000.AC-02** — `docker compose --profile full up --wait` conclui com todos os serviços saudáveis e `/health/ready` 200.
- **DEP-000.AC-03** — Nenhum segredo real versionado (gitleaks limpo); `.env.example` cobre todas as variáveis exigidas pela validação de configuração.
- **DEP-000.AC-04** — Com `ASPNETCORE_ENVIRONMENT=Production` e segredos de dev/ausentes, a API falha ao iniciar com mensagem clara.
- **DEP-000.AC-05** — `seed` executado duas vezes não duplica dados; `seed --demo` recusa executar fora de Development.
- **DEP-000.AC-06** — A API conecta com `nexora_app`, que não possui `BYPASSRLS` nem ownership de tabelas (teste de integração consulta `pg_roles`/`pg_tables`).
- **DEP-000.AC-07** — Backup e restore documentados executam com sucesso e o restore preserva dados (checklist da Fase H).
- **DEP-000.AC-08** — Portas do compose publicadas somente em `127.0.0.1`.
