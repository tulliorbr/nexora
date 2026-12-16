# Nexora

SaaS multi-tenant para gestão de organizações: membros, equipes, papéis e permissões, auditoria e planos.
Desenvolvido com **Spec-Driven Development**: toda funcionalidade nasce de uma spec com critérios de aceite
verificáveis (veja [`specs/`](specs/README.md)).

| Camada | Tecnologia |
|---|---|
| Backend | .NET 10 (LTS), ASP.NET Core Minimal APIs, EF Core 10, PostgreSQL 18 com Row-Level Security |
| Frontend | React 19, TypeScript 5.9 (strict), Vite, TanStack Router/Query, React Hook Form + Zod, Tailwind v4 + shadcn/ui |
| Qualidade | xUnit v3, Testcontainers, NetArchTest, Vitest, Testing Library, MSW, axe, Playwright |
| Operação | Docker Compose, OpenTelemetry → Aspire Dashboard, GitHub Actions |

> Estado atual: **M1 — identidade básica** (cadastro, verificação de e-mail, login/logout, recuperação de senha).
> Organizações chegam no M3 (veja o [backlog](specs/plan/backlog.md)).

## Pré-requisitos

- Docker (Desktop) com Compose v2
- .NET SDK 10 (10.0.100 ou mais recente) com runtime ASP.NET Core **≥ 10.0.16** — versões anteriores têm a
  vulnerabilidade GHSA-jhxf-6qff-p2jg (D-036); confira com `dotnet --list-runtimes`
- Node.js 24
- Bash (no Windows: Git Bash)

## Primeira execução

```bash
# 1. Senhas locais aleatórias e chave ES256 de assinatura do JWT em infra/.env (fora do git)
#    + connection strings e chave em dotnet user-secrets
bash infra/scripts/init-env.sh

# 2. Certificado HTTPS de desenvolvimento (cookies Secure/SameSite como em produção, D-005)
dotnet dev-certs https --trust
bash infra/scripts/export-dev-cert.sh

# 3. Dependências: PostgreSQL 18 (:55432), Mailpit (:8025), Aspire Dashboard (:18888)
docker compose -f infra/compose.yaml --env-file infra/.env up -d --wait

# 4. Migrations (role nexora_owner) e seed idempotente
dotnet run --project backend/src/Nexora.Tools -- migrate
dotnet run --project backend/src/Nexora.Tools -- seed

# 5. API (https://localhost:5001) — em outro terminal
dotnet watch --project backend/src/Nexora.Api

# 6. SPA (https://localhost:5173, proxy de /api para a API — mesma origem)
cd frontend && npm install && npm run dev
```

Se a porta 5173 estiver ocupada por outro projeto, escolha outra porta para a SPA e aponte os links dos e-mails
para ela (o Vite usa `strictPort` e falha em vez de trocar de porta sozinho):

```bash
# terminal da API
Email__PublicBaseUrl=https://localhost:5174 dotnet watch --project backend/src/Nexora.Api
# terminal da SPA (e também do `npm run e2e`)
NEXORA_WEB_PORT=5174 npm run dev
```

| Endereço | O que é |
|---|---|
| https://localhost:5173 | SPA (desenvolvimento) |
| https://localhost:5001/scalar | Referência da API (somente Development) |
| https://localhost:5001/health/ready | Readiness (banco + migrations) |
| http://localhost:8025 | Mailpit — caixa de entrada de todos os e-mails enviados localmente |
| http://localhost:18888 | Aspire Dashboard — traces, métricas e logs |

### Modo Compose completo

API servindo a SPA compilada em https://localhost:8443, com o migrator executado antes:

```bash
docker compose -f infra/compose.yaml --env-file infra/.env --profile full up -d --build --wait
```

### Recriar o banco local

Os dados locais ficam no volume `nexora_pgdata`. Para recomeçar do zero, pare o Compose removendo os volumes
(`docker compose -f infra/compose.yaml --env-file infra/.env down -v`), suba novamente e rode `migrate`.
Isso **apaga todos os dados locais**.

## Testes

```bash
# Backend: unitários, arquitetura e integração (PostgreSQL real via Testcontainers; requer Docker)
cd backend && dotnet test

# Contrato OpenAPI: regenerar contracts/openapi.json após mudar a API, depois o cliente TS
UPDATE_CONTRACTS=1 dotnet test --project tests/Nexora.IntegrationTests
cd ../frontend && npm run api:generate

# Frontend
npm run lint && npm run typecheck && npm test

# E2E (com Postgres + Mailpit do Compose, migrations aplicadas e a API em execução)
# Os e-mails de verificação/recuperação são lidos pela API do Mailpit (MAILPIT_URL, padrão http://localhost:8025)
npx playwright install chromium
npm run e2e
```

## Estrutura

```
backend/   solução .NET (host, building blocks, módulos, migrations, tools, testes)
frontend/  SPA React
contracts/ openapi.json versionado (fonte do cliente TypeScript)
infra/     compose, init do Postgres (roles), scripts, Dockerfile
specs/     discovery, specs, ADRs, plano, rastreabilidade
```

## Segurança

Segredos nunca são versionados: `infra/.env`, `infra/certs/` e user-secrets ficam fora do git. O CI roda
varredura de segredos, auditoria de dependências e verificação de testes ignorados.
