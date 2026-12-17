<div align="center">

# Nexora

**SaaS multi-tenant para gestão de organizações: membros, equipes, papéis e permissões, auditoria e planos, com isolamento entre clientes garantido no próprio banco de dados.**

[![CI](https://github.com/tulliorbr/nexora/actions/workflows/ci.yml/badge.svg)](https://github.com/tulliorbr/nexora/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![React 19](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black)
![TypeScript](https://img.shields.io/badge/TypeScript-strict-3178C6?logo=typescript&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-18%20%2B%20RLS-4169E1?logo=postgresql&logoColor=white)
![OpenAPI](https://img.shields.io/badge/OpenAPI-3.1-6BA539?logo=openapiinitiative&logoColor=white)
[![Licença MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-green)](LICENSE)

![Cadastro do Nexora com validação acessível](docs/screenshots/02-cadastro-validacao.png)

</div>

## Status

> 🚧 **Em construção, por marcos.** A fundação (M0) e a **identidade** (M1: cadastro, confirmação de e-mail,
> login, logout e recuperação de senha) estão prontas e testadas. Sessões, organizações, convites, permissões,
> equipes, auditoria na interface e planos chegam nos próximos marcos ([roadmap](#roadmap)).

Conta de demonstração local: `ana.souza@exemplo.com` / `correct horse battery staple`, criada pelo
`npm run screenshots` (veja [Rodando localmente](#rodando-localmente)). Todo e-mail enviado aparece no Mailpit,
em http://localhost:8025, sem provedor real.

## O que ele faz

| | |
|---|---|
| 🪪 **Cadastro e confirmação de e-mail** | Conta criada como pendente, link de uso único com validade, reenvio com limite. Respostas idênticas para e-mail novo ou já cadastrado: ninguém descobre quem tem conta |
| 🔐 **Login seguro** | Sessão em cookies `HttpOnly` com JWT ES256, revogação no servidor, limite de sessões por usuário e bloqueio progressivo após tentativas erradas |
| 🔁 **Recuperação de senha** | Link por e-mail válido por 30 minutos; ao redefinir, todas as sessões são encerradas e o usuário é avisado |
| 🧾 **Auditoria** | Toda ação sensível gera um evento imutável, com catálogo fechado de ações e metadados filtrados (nada de senhas ou tokens) |
| 🛡️ **Proteção contra abuso** | Rate limiting por IP e por e-mail, CSRF em toda mutação, IP de origem só aceito de proxies confiáveis |
| ♿ **Acessível e em português** | Mensagens pt-BR por código de erro, resumo de erros com foco gerenciado, validação com axe em cada tela |
| 🏢 **Multi-tenancy** _(M3+)_ | Organizações isoladas por Row-Level Security no PostgreSQL, membros, convites, equipes, papéis e planos |

## Telas

| Login | Cadastro preenchido |
|---|---|
| ![Login](docs/screenshots/01-login.png) | ![Cadastro](docs/screenshots/03-cadastro-preenchido.png) |
| **Confirme seu e-mail** | **E-mail de confirmação (Mailpit)** |
| ![Verifique seu e-mail](docs/screenshots/04-verifique-seu-email.png) | ![E-mail de confirmação](docs/screenshots/05-email-de-confirmacao.png) |
| **Erro genérico: não revela se a conta existe** | **Área autenticada** |
| ![Erro de login](docs/screenshots/07-login-erro.png) | ![Área logada](docs/screenshots/08-area-logada.png) |
| **Recuperação com resposta uniforme** | **E-mail de redefinição** |
| ![Esqueci a senha](docs/screenshots/11-esqueci-a-senha-enviado.png) | ![E-mail de redefinição](docs/screenshots/12-email-de-redefinicao.png) |

**Contrato da API**: OpenAPI 3.1 gerado pelo backend, versionado e usado para gerar os tipos do cliente TypeScript.

![Referência da API](docs/screenshots/14-documentacao-da-api.png)

<details>
<summary>No celular</summary>

| Login | Cadastro | Área logada |
|---|---|---|
| ![Login no celular](docs/screenshots/15-mobile-login.png) | ![Cadastro no celular](docs/screenshots/16-mobile-cadastro.png) | ![Área logada no celular](docs/screenshots/17-mobile-area-logada.png) |

</details>

Todas as capturas, com descrição, estão em [`docs/screenshots/`](docs/screenshots/README.md).

## Destaques de engenharia

Num SaaS multi-tenant, o erro que não pode acontecer é **um cliente ver dados de outro**. O projeto trata isso
como requisito de arquitetura, não como cuidado de cada endpoint.

- **Isolamento no banco, não só no código.** A aplicação conecta com um papel sem privilégios de dono e o
  PostgreSQL aplica Row-Level Security com variáveis de sessão definidas por transação. O `tenant_id` enviado
  pelo cliente nunca é aceito como prova de autorização. ([ADR-003](specs/decisions/ADR-003-multi-tenancy.md))
- **Uma conexão e uma transação por requisição.** Todos os módulos compartilham a mesma unidade de trabalho, então
  a alteração, o evento de auditoria e o e-mail na outbox são gravados juntos ou não são gravados.
  ([ADR-007](specs/decisions/ADR-007-transactional-outbox.md))
- **Bugs de concorrência caçados com teste.** Um descarte duplo da unidade de trabalho fazia uma requisição desfazer
  a transação de outra que tinha reaproveitado a mesma conexão do pool. Foi reproduzido com um teste de regressão
  que falha sem a correção.
- **Autenticação sem atalhos.**
  - Cookies `__Host-` `HttpOnly`/`Secure`/`SameSite=Strict`; nenhum token acessível ao JavaScript, conferido no E2E.
  - CSRF com token duplo, rate limiting com janela deslizante testável com relógio falso.
  - Senhas com PBKDF2 e rehash transparente; tempo de resposta igual para e-mail existente ou não (teste estatístico).
  - Tokens de uso único armazenados só como hash e enviados no fragmento da URL (`#token=`), que não vai para os logs.
    ([ADR-002](specs/decisions/ADR-002-authentication-model.md), [ADR-005](specs/decisions/ADR-005-same-origin-csrf.md))
- **Contrato como fonte da verdade.** O `openapi.json` é versionado; um teste falha se a API divergir dele e o CI
  falha se o cliente TypeScript gerado estiver desatualizado. Os erros seguem RFC 9457 com `code` estável e `traceId`.
  ([ADR-010](specs/decisions/ADR-010-openapi-ts-client.md))
- **Fronteiras de módulo verificadas.** Monólito modular com contratos explícitos entre módulos, checado por testes
  de arquitetura (NetArchTest). ([ADR-001](specs/decisions/ADR-001-modular-monolith.md))
- **Observabilidade.** OpenTelemetry (traces, métricas e logs estruturados) visível no Aspire Dashboard, com métricas
  de segurança como bloqueios e limites atingidos. ([ADR-009](specs/decisions/ADR-009-observability.md))

### Arquitetura

```mermaid
flowchart LR
  subgraph Browser["Navegador (React + TS)"]
    UI[Telas] --> RQ[TanStack Router + Query]
    RQ --> CL[Cliente tipado pelo OpenAPI]
  end
  CL -- "HTTPS mesma origem · cookies HttpOnly + CSRF" --> API
  subgraph Server["ASP.NET Core (.NET 10) · monólito modular"]
    API[Minimal APIs] --> MOD[Identity · Audit · Notifications · Organizations…]
    MOD --> UOW[Unit of Work: 1 conexão + 1 transação]
    UOW --> DB[(PostgreSQL 18 + RLS)]
    DB -- "outbox (mesma transação)" --> MAIL[Envio de e-mails]
  end
  MAIL --> MP[Mailpit local]
  Server -. OTLP .-> OBS[Aspire Dashboard]
```

## Stack

| Camada | Tecnologias |
|---|---|
| Frontend | React 19, TypeScript (strict), Vite, TanStack Router e Query, React Hook Form + Zod, Tailwind CSS 4 + shadcn/ui, openapi-fetch |
| Backend | ASP.NET Core (.NET 10 LTS) Minimal APIs, EF Core 10, JWT ES256, OpenAPI 3.1 + Scalar |
| Dados | PostgreSQL 18 com Row-Level Security, papéis separados para migrations e aplicação, outbox transacional |
| Qualidade | xUnit v3 + Testcontainers, NetArchTest, Vitest + Testing Library + MSW, axe, Playwright (desktop e mobile) |
| Operação | Docker Compose, Dockerfile multi-stage, GitHub Actions (com varredura de segredos e auditoria de dependências), OpenTelemetry + Aspire Dashboard |

## Rodando localmente

Requer Docker, .NET SDK 10 (runtime ASP.NET Core **≥ 10.0.16**), Node.js 24 e Bash (no Windows, Git Bash).

```bash
bash infra/scripts/init-env.sh                                            # segredos locais aleatórios (fora do git)
dotnet dev-certs https --trust && bash infra/scripts/export-dev-cert.sh   # HTTPS local
docker compose -f infra/compose.yaml --env-file infra/.env up -d --wait   # Postgres, Mailpit e Aspire
dotnet run --project backend/src/Nexora.Tools -- migrate                  # migrations
dotnet watch --project backend/src/Nexora.Api                             # API em https://localhost:5001
cd frontend && npm install && npm run dev                                 # app em https://localhost:5173
```

| Endereço | O que é |
|---|---|
| https://localhost:5173 | Aplicação |
| http://localhost:8025 | Mailpit: caixa de entrada de todos os e-mails enviados localmente |
| https://localhost:5001/scalar | Referência interativa da API |
| http://localhost:18888 | Aspire Dashboard: traces, métricas e logs |

<details>
<summary>Detalhes, outras portas e modo Compose completo</summary>

**Passo a passo comentado**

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

Confira o runtime com `dotnet --list-runtimes`: versões anteriores a 10.0.16 têm a vulnerabilidade
GHSA-jhxf-6qff-p2jg (D-036). O endpoint https://localhost:5001/health/ready indica se banco e migrations estão ok.

**Porta 5173 ocupada por outro projeto?** Escolha outra porta para a SPA e aponte os links dos e-mails para ela
(o Vite usa `strictPort` e falha em vez de trocar de porta sozinho):

```bash
# terminal da API
Email__PublicBaseUrl=https://localhost:5174 dotnet watch --project backend/src/Nexora.Api
# terminal da SPA (e também do `npm run e2e` e do `npm run screenshots`)
NEXORA_WEB_PORT=5174 npm run dev
```

**Modo Compose completo**: API servindo a SPA compilada em https://localhost:8443, com o migrator executado antes:

```bash
docker compose -f infra/compose.yaml --env-file infra/.env --profile full up -d --build --wait
```

**Recriar o banco local**: os dados ficam no volume `nexora_pgdata`. Para recomeçar do zero, rode
`docker compose -f infra/compose.yaml --env-file infra/.env down -v`, suba novamente e rode `migrate`.
Isso **apaga todos os dados locais**.

**Conta de demonstração e capturas de tela**: com a stack rodando, `cd frontend && npm run screenshots` cria a conta
`ana.souza@exemplo.com` (se ainda não existir) e regenera as imagens em `docs/screenshots/`.

</details>

## Testes

| Suíte | Comando | Cobre |
|---|---|---|
| Unitários e arquitetura | `cd backend && dotnet test` | Domínio de identidade, política de senha, limitador de taxa, templates de e-mail, fronteiras entre módulos |
| Integração | (incluída acima) | **PostgreSQL real via Testcontainers**: cadastro, verificação, login, tokens forjados, bloqueio, rate limiting, RLS e permissões da auditoria, concorrência da unidade de trabalho, contrato OpenAPI |
| Frontend | `cd frontend && npm run lint && npm run typecheck && npm test` | Formulários, guardas de rota, sessão entre abas, mapeamento de erros do servidor, acessibilidade (axe) |
| E2E | `cd frontend && npm run e2e` | Stack real em desktop e mobile: cadastro → e-mail no Mailpit → confirmação → login → logout, recuperação de senha, logout em várias abas, nenhum token exposto ao JavaScript |

Hoje: **159** testes de backend, **88** de frontend e **26** cenários E2E (13 fluxos × 2 dispositivos). O CI
falha se encontrar teste ignorado sem justificativa declarada.

<details>
<summary>Contrato OpenAPI e E2E</summary>

```bash
# Regenerar contracts/openapi.json após mudar a API, depois o cliente TS
cd backend && UPDATE_CONTRACTS=1 dotnet test --project tests/Nexora.IntegrationTests
cd ../frontend && npm run api:generate

# E2E: requer Postgres + Mailpit do Compose, migrations aplicadas e a API em execução.
# Os e-mails são lidos pela API do Mailpit (MAILPIT_URL, padrão http://localhost:8025)
npx playwright install chromium
npm run e2e
```

</details>

## Roadmap

| Marco | Escopo | Status |
|---|---|---|
| M0 | Fundação: solução, banco com papéis, Compose, CI, observabilidade | ✅ |
| M1 | Identidade: cadastro, confirmação de e-mail, login/logout, recuperação de senha, auditoria | ✅ |
| M2 | Sessões: renovação silenciosa, listar e encerrar sessões | ⏳ |
| M3 | Organizações com Row-Level Security | ⏳ |
| M4 | Membros e convites | ⏳ |
| M5 | Autorização completa (papéis e permissões) | ⏳ |
| M6 | Equipes | ⏳ |
| M7 | Auditoria na interface | ⏳ |
| M8 | Planos e billing (provedor simulado) | ⏳ |
| M9 | Login com Google | ⏳ |
| M10 | LGPD: exportação e exclusão de dados | ⏳ |
| M11 | Release local | ⏳ |

Detalhes por tarefa no [backlog](specs/plan/backlog.md).

## Como foi construído

Com **Spec-Driven Development**: cada comportamento nasce numa spec com critérios de aceite verificáveis, vira
tarefa no backlog, código e teste, e só é dado como pronto com autorização e isolamento verificados.

- [`specs/`](specs/README.md): discovery, requisitos funcionais e não funcionais, arquitetura, modelo de dados,
  autenticação, multi-tenancy, autorização, auditoria, planos, contratos de API, observabilidade, testes, deploy,
  privacidade (LGPD) e UI/UX.
- [`specs/decisions/`](specs/decisions): 10 ADRs com alternativas e trade-offs, mais o
  [registro de decisões](specs/decisions/decision-log.md) do dia a dia.
- [`specs/plan/backlog.md`](specs/plan/backlog.md): plano incremental com o status de cada tarefa.
- [`specs/traceability.md`](specs/traceability.md): matriz requisito → spec → tarefa → teste.

```
backend/   solução .NET (host, building blocks, módulos, migrations, tools, testes)
frontend/  SPA React
contracts/ openapi.json versionado (fonte do cliente TypeScript)
infra/     compose, init do Postgres (roles), scripts, Dockerfile
specs/     discovery, specs, ADRs, plano, rastreabilidade
docs/      capturas de tela
```

## Segurança

Segredos nunca são versionados: `infra/.env`, `infra/certs/` e user-secrets ficam fora do git. O CI roda varredura
de segredos, auditoria de dependências e verificação de testes ignorados. Os requisitos de privacidade estão em
[`specs/16-privacy-lgpd`](specs/16-privacy-lgpd), sem pretensão de conformidade jurídica automática.

## Licença

Distribuído sob a licença [MIT](LICENSE).
