# ARCH-000 — Arquitetura

| Campo | Valor |
|---|---|
| ID | ARCH-000 |
| Status | Em revisão (Fase C) |
| Última revisão | 2026-12-15 |
| Base | DISC-000 §6, 06-authentication, NFR-000, D-001…D-010 |
| ADRs | ADR-001 a ADR-010 (`specs/decisions/`) |
| Modelo de dados | [`05-data-model`](../05-data-model/README.md) |

## 1. Visão geral

Um **monólito modular** ASP.NET Core 10 (ADR-001). Ele serve a API REST `/api/v1`, os workers em background e, no modo Compose completo, a SPA compilada. Tudo na **mesma origem** (ADR-005) e sobre um único PostgreSQL 18, com um schema por módulo e isolamento de tenant em duas camadas: aplicação + RLS (ADR-003). Execução **somente local** por ora (D-003), sobre HTTPS com certificado de desenvolvimento (D-005).

## 2. C4 — Contexto

```mermaid
flowchart LR
    user([Pessoa usuária<br/>Owner · Admin · Manager · Member · Convidado]):::person
    nexora[[Nexora<br/>SaaS multi-tenant de gestão de organizações]]:::system
    google[(Google Identity<br/>OIDC)]:::ext
    smtp[(Servidor SMTP<br/>Mailpit local)]:::ext
    pay[(Provedor de pagamento<br/>adaptador Dev · Stripe futuro)]:::ext
    otel[(Backend OTLP<br/>Aspire Dashboard local)]:::ext

    user -- "HTTPS (navegador)" --> nexora
    nexora -- "Authorization Code + PKCE" --> google
    nexora -- "SMTP: verificação, reset, convites, alertas" --> smtp
    nexora -- "checkout" --> pay
    pay -- "webhooks assinados (HMAC)" --> nexora
    nexora -- "OTLP: traces, métricas, logs" --> otel

    classDef person fill:#08427b,color:#fff,stroke:#052e56
    classDef system fill:#1168bd,color:#fff,stroke:#0b4884
    classDef ext fill:#8a8a8a,color:#fff,stroke:#5c5c5c
```

## 3. C4 — Containers

### 3.1 Modo desenvolvimento (hot reload)
```mermaid
flowchart TB
    browser([Navegador])
    subgraph host [Máquina do desenvolvedor]
        vite["Vite dev server<br/>https://localhost:5173<br/>SPA React + TS"]
        api["Nexora.Api (dotnet watch)<br/>https://localhost:5001<br/>REST + workers"]
    end
    subgraph compose [docker compose — dependências]
        pg[("PostgreSQL 18<br/>:5432")]
        mail["Mailpit<br/>SMTP :1025 · UI :8025"]
        dash["Aspire Dashboard<br/>OTLP :4317 · UI :18888"]
        oidc["mock-oauth2-server<br/>:8090 (perfil opcional)"]
    end
    browser -- "HTML/JS e /api/*" --> vite
    vite -- "proxy /api → mesma origem" --> api
    api -- "Npgsql (nexora_app / nexora_system)" --> pg
    api -- SMTP --> mail
    api -- OTLP --> dash
    api -. "OIDC (sem credenciais Google)" .-> oidc
```

### 3.2 Modo Compose completo (próximo de produção)
```mermaid
flowchart TB
    browser([Navegador])
    subgraph compose [docker compose --profile full]
        api["nexora-api<br/>https://localhost:8443<br/>API + SPA estática + workers"]
        migrator["nexora-migrator<br/>(bundle EF, roda e sai)"]
        pg[("PostgreSQL 18")]
        mail[Mailpit]
        dash[Aspire Dashboard]
    end
    browser -- "HTTPS (mesma origem)" --> api
    migrator -- "nexora_owner" --> pg
    api -- "nexora_app / nexora_system" --> pg
    api --> mail
    api --> dash
```

O `nexora-api` só sobe depois que o `nexora-migrator` termina com sucesso (`depends_on: condition: service_completed_successfully`). Migrations nunca rodam no startup da API (NFR-MIG-01).

## 4. Módulos e componentes

| Módulo | Schema | Responsabilidade | Contrato público (`*.Contracts`) |
|---|---|---|---|
| **Identity** | `identity` | Usuários, senha, verificação, reset, login externo, sessões, refresh, anti-abuso | `ICurrentUser`, `IUserDirectory` (nome/e-mail de usuários por id), eventos `UserDeleted` |
| **Organizations** | `orgs` | Organizações, memberships, convites, papéis, permissões, invariante do Owner, resolução de tenant | `ITenantContext`, `IMembershipResolver`, `Permission`, eventos `MemberRemoved`, `MemberSuspended`, `OrganizationDeleted` |
| **Teams** | `teams` | Equipes e membros de equipe | — (consome eventos de Organizations) |
| **Audit** | `audit` | Gravação transacional e consulta de eventos; retenção | `IAuditLog` |
| **Billing** | `billing` | Planos, limites, assinatura, abstração de provedor, webhooks | `IPlanLimits`, eventos `PlanChanged` |
| **Notifications** | `infra` (outbox) | Templates e envio de e-mail via outbox | `IEmailOutbox` |
| **BuildingBlocks** | `infra` | UoW/transação, GUCs de RLS, outbox, `Result`/erros, ProblemDetails, IDs, tempo, endpoints, observabilidade | (biblioteca compartilhada) |

### 4.1 Componentes — Identity
```mermaid
flowchart LR
    subgraph Identity
        E1[Endpoints<br/>auth/*] --> H1[Handlers<br/>Signup · Verify · Login · Logout<br/>Forgot · Reset · Change · Refresh<br/>ExternalLogin · Sessions]
        H1 --> D1[Domain<br/>User · Session · RefreshToken<br/>UserToken · ExternalLogin<br/>PasswordPolicy · LockoutPolicy<br/>RefreshClassifier]
        H1 --> S1[Serviços<br/>AccessTokenIssuer · SessionValidator<br/>PasswordHasher · EmailNormalizer<br/>UserAgentParser]
        H1 --> R1[(IdentityDbContext)]
        S1 --> C1[[Cache em memória<br/>status de sessão 30 s]]
    end
    H1 -- IAuditLog --> Audit
    H1 -- IEmailOutbox --> Notifications
```

### 4.2 Componentes — Organizations
```mermaid
flowchart LR
    subgraph Organizations
        E2[Endpoints<br/>orgs/* · members/* · invitations/*] --> F2[TenantResolutionFilter<br/>PermissionFilter]
        F2 --> H2[Handlers<br/>CreateOrg · UpdateOrg · DeleteOrg<br/>Invite · Resend · Cancel · Accept · Decline<br/>ChangeRole · Suspend · Reactivate · Remove<br/>TransferOwnership · Leave]
        H2 --> D2[Domain<br/>Organization · Membership · Invitation<br/>Role → Permission matrix<br/>OwnerInvariant · RoleHierarchy]
        H2 --> R2[(OrganizationsDbContext)]
    end
    H2 -- IPlanLimits --> Billing
    H2 -- IAuditLog --> Audit
    H2 -- IEmailOutbox --> Notifications
    H2 -- "eventos (mesma transação)" --> Teams
```

### 4.3 Componentes — Teams, Audit, Billing, Notifications
```mermaid
flowchart LR
    subgraph Teams
        E3[Endpoints teams/*] --> H3[Handlers<br/>Create · Rename · Delete<br/>AddMember · RemoveMember · SetLead]
        H3 --> D3[Domain<br/>Team · TeamMember]
        EV3[Handler de evento<br/>MemberRemoved → remove das equipes] --> D3
    end
    subgraph Audit
        W4[AuditLog.Record<br/>na transação corrente] --> T4[(audit.audit_events)]
        Q4[Endpoints audit/*<br/>consulta por cursor] --> T4
        J4[RetentionJob] --> T4
    end
    subgraph Billing
        E5[Endpoints billing/*] --> H5[Handlers<br/>GetPlan · StartCheckout]
        WH5[Webhook endpoint<br/>sem CSRF, assinatura HMAC] --> P5[IPaymentProvider<br/>DevPaymentProvider · StripeProvider futuro]
        WH5 --> I5[(billing.webhook_events<br/>idempotência)]
        L5[PlanLimits] --> PL5[(billing.plans · subscriptions)]
    end
    subgraph Notifications
        O6[EmailOutbox.Enqueue] --> OB[(infra.outbox_messages)]
        OW[OutboxProcessor] --> OB
        OW --> SM[SmtpEmailSender · MailKit]
    end
```

## 5. Regras de dependência

| De \ Para | BuildingBlocks | Contracts de outro módulo | Internals de outro módulo | Tabelas de outro módulo |
|---|:-:|:-:|:-:|:-:|
| Módulo X (Domain) | ✅ (só tipos base, sem infraestrutura) | ❌ | ❌ | ❌ |
| Módulo X (Application) | ✅ | ✅ | ❌ | ❌ |
| Módulo X (Infrastructure/Endpoints) | ✅ | ✅ | ❌ | ❌ (exceto FKs declaradas em 05-data-model §3) |
| Nexora.Api (host) | ✅ | ✅ | só `Add<X>Module()`/`Map<X>Endpoints()` | ❌ |
| Contracts | ✅ (tipos primitivos/base) | ❌ | ❌ | — |

```mermaid
flowchart TB
    Api[Nexora.Api] --> Mods
    subgraph Mods [Módulos]
        Id[Identity]
        Org[Organizations]
        Tm[Teams]
        Au[Audit]
        Bi[Billing]
        No[Notifications]
    end
    Id --> AuC[Audit.Contracts] & NoC[Notifications.Contracts]
    Org --> IdC[Identity.Contracts] & BiC[Billing.Contracts] & AuC & NoC
    Tm --> OrgC[Organizations.Contracts] & AuC & BiC
    Bi --> OrgC & AuC & NoC
    Au --> OrgC & IdC
    Mods --> BB[Nexora.BuildingBlocks]
    AuC & NoC & IdC & BiC & OrgC --> BB
```

Ciclos entre módulos são proibidos. Se dois módulos precisam conversar nos dois sentidos, um deles reage a **eventos** do outro. Verificação: NetArchTest em `Nexora.ArchitectureTests` (NFR-MNT-01). Tudo dentro de um módulo é `internal`, exceto o registro do módulo e os `Contracts`. Os testes acessam via `InternalsVisibleTo`.

## 6. Layout do repositório

```
nexora/
├─ backend/
│  ├─ Nexora.slnx
│  ├─ Directory.Build.props          # net10.0, Nullable, TreatWarningsAsErrors, AnalysisLevel
│  ├─ Directory.Packages.props       # Central Package Management
│  ├─ .editorconfig
│  ├─ src/
│  │  ├─ Nexora.Api/                 # host: Program.cs, pipeline, OpenAPI, composição dos módulos, SPA estática
│  │  ├─ Nexora.BuildingBlocks/      # Results, Errors, UoW, RLS GUCs, Outbox, Endpoints, Ids, Clock, Telemetry
│  │  ├─ Nexora.Migrations/          # MigrationsDbContext (agrega configurações de todos os módulos) + migrations + SQL de RLS
│  │  ├─ Nexora.Tools/               # CLI: migrate, seed, demo, keys generate
│  │  └─ Modules/
│  │     ├─ Identity/
│  │     │  ├─ Nexora.Modules.Identity/
│  │     │  │  ├─ Domain/  Application/  Infrastructure/  Endpoints/
│  │     │  │  └─ IdentityModule.cs  # AddIdentityModule() / MapIdentityEndpoints()
│  │     │  └─ Nexora.Modules.Identity.Contracts/
│  │     ├─ Organizations/  (idem + .Contracts)
│  │     ├─ Teams/          (sem .Contracts no R1)
│  │     ├─ Audit/          (idem + .Contracts)
│  │     ├─ Billing/        (idem + .Contracts)
│  │     └─ Notifications/  (idem + .Contracts)
│  └─ tests/
│     ├─ Nexora.UnitTests/           # domínio e serviços puros, por módulo em pastas
│     ├─ Nexora.IntegrationTests/    # WebApplicationFactory + Testcontainers (Postgres, mock OIDC)
│     │  ├─ Api/<Módulo>/  Security/Isolation/  Security/Authorization/  Rls/  Migrations/  Concurrency/
│     ├─ Nexora.ArchitectureTests/   # NetArchTest + registro de endpoints (NFR-SEC-02)
│     └─ Nexora.TestKit/             # builders, fixtures, FakeTimeProvider, clientes autenticados
├─ frontend/
│  ├─ package.json  vite.config.ts  tsconfig.json  eslint.config.js  components.json
│  ├─ src/
│  │  ├─ main.tsx
│  │  ├─ app/                        # providers (QueryClient, Router), layout raiz, error boundary
│  │  ├─ routes/                     # rotas file-based do TanStack Router
│  │  │  ├─ __root.tsx
│  │  │  ├─ (public)/login.tsx signup.tsx verify-email.tsx forgot-password.tsx reset-password.tsx invitations.$token.tsx
│  │  │  └─ (app)/onboarding.tsx  settings/…  o/$orgSlug/{index,members,invitations,teams,audit,settings,billing}.tsx
│  │  ├─ features/
│  │  │  ├─ auth/  sessions/  organizations/  members/  invitations/  teams/  authorization/  audit/  billing/  privacy/
│  │  │  │  └─ <feature>/{api/ (hooks TanStack Query + query keys), components/, schemas/ (Zod), *.test.tsx}
│  │  ├─ shared/
│  │  │  ├─ ui/                      # componentes shadcn/ui (código versionado)
│  │  │  ├─ api/                     # client.ts (openapi-fetch + middlewares CSRF/refresh), schema.d.ts (gerado)
│  │  │  ├─ lib/                     # refresh-coordinator (Web Locks), broadcast, returnUrl, format
│  │  │  └─ hooks/
│  │  └─ test/                       # setup Vitest, MSW handlers, utilitários de render
│  └─ e2e/                           # Playwright: specs, fixtures (seed via API), axe
├─ infra/
│  ├─ compose.yaml                   # perfis: deps (padrão), full, oidc-mock
│  ├─ postgres/init/01-roles.sh      # cria roles nexora_owner/app/system a partir de variáveis
│  ├─ certs/                         # (gitignored) certificado dev exportado
│  ├─ .env.example
│  └─ scripts/                       # init-env, export-dev-cert, reset-db
├─ contracts/
│  ├─ openapi.json                   # gerado no build do backend; versionado; CI compara
│  └─ test-vectors/                  # vetores compartilhados backend/frontend (ex.: política de senha)
├─ specs/
├─ .github/workflows/ ci.yml  codeql.yml  dependency-review.yml
├─ README.md
└─ .gitignore  .gitattributes
```

## 7. Convenções de código

### 7.1 C# / backend
- `net10.0`, `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, `<AnalysisLevel>latest-recommended</AnalysisLevel>`, Central Package Management.
- File-scoped namespaces; classes `sealed` por padrão; `internal` por padrão dentro de módulos; `record` para DTOs/comandos; nada de `static` mutável.
- **Sem MediatR/AutoMapper** (ADR-001): o endpoint injeta o handler concreto; o mapeamento é explícito em métodos `ToResponse()`.
- Erros de negócio retornam `Result`/`Result<T>` com `Error(code, message, kind)`. Exceções ficam reservadas para o inesperado. O mapeamento `Error → ProblemDetails` é central (12-api-contracts).
- Tempo sempre via `TimeProvider`; IDs via `IIdGenerator` (UUIDv7); aleatoriedade criptográfica via `RandomNumberGenerator`.
- Async até o fim, com `CancellationToken` propagado, sem `.Result`/`.Wait()`.
- Nomes: `<Verbo><Recurso>Handler`, `<Verbo><Recurso>Request/Response`, endpoints em `Endpoints/<Recurso>/<Verbo><Recurso>Endpoint.cs`.
- Logs com `LoggerMessage` source generator e mensagens estruturadas; nunca interpolar dados sensíveis.
- Formatação: `dotnet format --verify-no-changes` no CI.

### 7.2 TypeScript / frontend
- `strict`, `noUncheckedIndexedAccess`, `exactOptionalPropertyTypes`; ESLint flat config (typescript-eslint strict-type-checked, react-hooks, jsx-a11y, import order); Prettier.
- Alias `@/` → `src/`. Exports nomeados; default export só nos arquivos de rota quando exigido.
- Estado remoto **somente** via TanStack Query, com uma fábrica de query keys por feature (`membersKeys.list(orgId, filters)`). Estado local via React. Sem store global.
- Formulários: React Hook Form + `zodResolver`. Erros `validation.failed` do servidor são mapeados para `setError` por campo.
- Nenhum token em JS: o cliente HTTP só adiciona `X-XSRF-TOKEN` e trata 401/409 de sessão (AUTH-006.FR-10).
- Componentes de UI acessíveis de `shared/ui` (shadcn/ui). Feature não importa feature (só `shared`), regra verificada por ESLint (`import/no-restricted-paths`).
- Testes colocados ao lado do código (`*.test.ts(x)`); E2E em `e2e/`.

### 7.3 Git e commits
Conventional Commits (`feat(identity): …`), branches `feat/<spec-id>-<slug>`, cada PR referencia IDs de spec e AC.

## 8. Pipeline de request

```mermaid
flowchart TB
    A[1 ForwardedHeaders<br/>só proxies conhecidos] --> B[2 ExceptionHandler → ProblemDetails<br/>+ StatusCodePages]
    B --> C[3 Security headers · HSTS fora de dev · HTTPS redirect]
    C --> D[4 Static files da SPA<br/>modo Compose; fallback index.html fora de /api]
    D --> E[5 Routing]
    E --> F[6 Authentication<br/>JWT do cookie __Host-nx_at]
    F --> G[7 SessionValidation<br/>sid ativo · cache 30 s]
    G --> H[8 RateLimiter<br/>políticas por IP / conta / usuário]
    H --> I[9 Antiforgery<br/>métodos inseguros em /api, exceto webhooks]
    I --> J[10 Authorization middleware<br/>autenticado vs. anônimo explícito]
    J --> K{Endpoint filters}
    K --> K1[11 UnitOfWork<br/>abre transação + set_config app.user_id]
    K1 --> K2[12 TenantResolution<br/>rotas /orgs/orgId: membership ativo → set_config app.org_id]
    K2 --> K3[13 Permission<br/>IAuthorizationService com permissão do endpoint + recurso]
    K3 --> K4[14 Validation<br/>FluentValidation]
    K4 --> L[15 Handler → commit/rollback]
```

Notas de ordenação:
- **Authentication antes do RateLimiter**, para que a política `api-authenticated` particione por usuário. As políticas anônimas (login, signup) particionam por IP/e-mail e não dependem de autenticação. Validar o JWT custa pouco.
- **Antiforgery antes de qualquer acesso ao banco**: rejeita requests forjados sem abrir transação. O `UseAntiforgery()` nativo só valida formulários, então usamos um middleware que chama `IAntiforgery.ValidateRequestAsync` em `POST/PUT/PATCH/DELETE` sob `/api`, exceto endpoints com metadado `[SkipAntiforgery]` (webhooks).
- **Tenant e permissão em endpoint filters, não em middleware**: dependem da transação aberta (os GUCs de RLS são `SET LOCAL`) e dos parâmetros de rota já vinculados.
- Endpoint sem metadado `RequirePermission`, `RequireAuthenticatedUser` ou `AllowAnonymous` explícito faz um teste de arquitetura falhar (NFR-SEC-02).

### 8.1 Organização dos endpoints (Minimal APIs)
- Cada endpoint é uma classe que implementa `IEndpoint { void Map(IEndpointRouteBuilder app); }`. O módulo descobre os seus por varredura do próprio assembly em `Map<X>Endpoints()`.
- Grupos: `/api/v1/auth`, `/api/v1/me`, `/api/v1/orgs` (criar/listar), `/api/v1/orgs/{orgId:guid}` (com `TenantResolutionFilter`), `/api/v1/invitations` (aceite por token), `/api/v1/billing/webhooks/{provider}`.
- Autorização declarativa: `.RequirePermission(Permissions.Members.Invite)`, que adiciona metadado lido pelo `PermissionFilter`. Um `IAuthorizationPolicyProvider` gera políticas `perm:<nome>` sob demanda.

## 9. Transação, unit of work, outbox e auditoria

```mermaid
sequenceDiagram
    participant EP as Endpoint
    participant UoW as UnitOfWork (scoped)
    participant H as Handler
    participant DB as PostgreSQL
    EP->>UoW: Begin (conexão nexora_app)
    UoW->>DB: BEGIN; SELECT set_config('app.user_id', :uid, true)
    EP->>DB: (TenantResolution) membership? → set_config('app.org_id', :oid, true)
    EP->>H: Handle(request)
    H->>DB: SELECT … FOR UPDATE em orgs.organizations (quando há invariante)
    H->>H: regras de domínio (Result)
    H->>UoW: entidades alteradas + IAuditLog.Record(...) + IEmailOutbox.Enqueue(...)
    UoW->>UoW: despacha eventos de domínio in-process (ex.: MemberRemoved → Teams)
    UoW->>DB: SaveChanges de todos os DbContexts na MESMA transação
    UoW->>DB: COMMIT
    Note over UoW,DB: falha em qualquer passo → ROLLBACK de tudo (NFR-CON-01)
```

- **Um DbContext por módulo** em runtime (cada um mapeia só as próprias entidades). Todos compartilham a mesma `NpgsqlConnection` e `DbTransaction` do UoW (`Database.UseTransaction`).
- **Uma transação por request** que acessa o banco (inclusive leituras, como transação read-only), porque os GUCs de RLS são locais à transação. Sem GUC, as políticas retornam zero linhas (falha fechada).
- **Auditoria explícita**: o handler chama `IAuditLog.Record(AuditEntry)`. Isso grava `audit.audit_events` no mesmo `SaveChanges`. Todo teste de comando de escrita verifica o evento (G-05).
- **Eventos de domínio** in-process são despachados antes do commit e só servem a reações que precisam ser atômicas (BR-12). Efeitos externos (e-mail) vão **sempre** pela outbox.
- **Invariantes concorrentes** (último Owner, limites de plano, convite único) usam `SELECT … FOR UPDATE` na linha da organização + constraints únicas parciais (NFR-CON-02).
- **Concorrência otimista** via `xmin` nas entidades editáveis; conflito → `409 concurrency.conflict`.
- **Idempotency-Key** (NFR-CON-04): filtro que grava `(user_id, endpoint, key, hash do request)` → resposta, em `infra.idempotency_keys`, na mesma transação.

## 10. Workers em background

Todos são `BackgroundService` no mesmo processo, usam a conexão `nexora_system` (05-data-model §4) e protegem cada execução com `pg_try_advisory_lock(<id do job>)`, prontos para mais de uma instância no futuro.

| Worker | Frequência | Função |
|---|---|---|
| `OutboxProcessor` | poll 2 s (lote 20, `FOR UPDATE SKIP LOCKED`) | Envia e-mails; retry exponencial (1 s → ~10 min), máximo de 8 tentativas → `dead_lettered_at`; restaura o `traceparent` da operação de origem (NFR-OBS-02) |
| `IdentityCleanupJob` | 1 h | Expurga contas não verificadas > 7 d (AUTH-001.FR-08), refresh tokens antigos, anonimiza sessões encerradas > 90 d (AUTH-006.FR-12), tokens consumidos/expirados |
| `InvitationExpiryJob` | 15 min | Materializa `Pending → Expired`; expurga convites finalizados > 30 d |
| `AuditRetentionJob` | diário | Remove eventos além da retenção do plano da org (AUD-003), em lotes |
| `OrganizationDeletionJob` | 1 h | Executa o expurgo/anonimização de orgs `PendingDeletion` vencidas (TEN-005) |
| `IdempotencyCleanupJob` | 1 h | Remove chaves > 24 h |

Encerramento gracioso: os workers respeitam o `stoppingToken` e terminam a mensagem corrente (NFR-AVL-05).

## 11. Configuração e segredos

| Seção | Chaves principais | Segredo? |
|---|---|---|
| `ConnectionStrings` | `App` (nexora_app), `System` (nexora_system), `Migrations` (nexora_owner, só Tools/migrator) | Sim (senhas) |
| `Authentication:Jwt` | `Issuer`, `Audience`, `AccessTokenMinutes`, `SigningKeys[] { Kid, PrivateKeyPem, Status: Active\|VerifyOnly }` | Sim (chaves) |
| `Authentication:Session` | `IdleDays=14`, `AbsoluteDays=30`, `RefreshGraceSeconds=10`, `MaxActiveSessions=20`, `RevocationCacheSeconds=30` | Não |
| `Authentication:Google` | `Enabled`, `Authority`, `ClientId`, `ClientSecret` | `ClientSecret` |
| `RateLimiting:Policies:<nome>` | `PermitLimit`, `WindowSeconds` | Não |
| `Email` | `Smtp:Host/Port/User/Password/UseTls`, `From`, `PublicBaseUrl` | Senha SMTP |
| `Billing` | `Provider=Dev`, `Dev:WebhookSecret`, `Dev:CheckoutEnabled` | `WebhookSecret` |
| `Telemetry` | `OtlpEndpoint`, `ServiceName`, `SamplingRatio` | Não |
| `ForwardedHeaders` | `KnownProxies[]` | Não |
| `Features` | `Captcha`, `GoogleLogin` | Não |

| Ambiente | Fonte de configuração | Observação |
|---|---|---|
| `Development` (dotnet watch) | `appsettings.json` + `appsettings.Development.json` + **user-secrets** | `Nexora.Tools keys generate` grava a chave ES256 em user-secrets |
| `Test` (integração) | `appsettings.Test.json` + overrides do `WebApplicationFactory` | Chaves efêmeras geradas no fixture; containers efêmeros |
| Compose `full` | variáveis de ambiente a partir de `infra/.env` (gitignored, criado de `.env.example` por `infra/scripts/init-env`) | `ASPNETCORE_ENVIRONMENT=Production` com certificado dev |

As opções são validadas no startup (`ValidateDataAnnotations().ValidateOnStart()`); configuração inválida impede o boot. O CI roda varredura de segredos (NFR-SEC-09).

## 12. Fluxos de sequência

### 12.1 Login
```mermaid
sequenceDiagram
    autonumber
    participant S as SPA
    participant P as Pipeline
    participant H as LoginHandler
    participant DB as PostgreSQL
    participant O as Outbox/Audit
    S->>P: POST /api/v1/auth/login + X-XSRF-TOKEN
    P->>P: RateLimiter (auth-login-ip, auth-login-account) · Antiforgery
    P->>H: UoW aberto (app.user_id vazio)
    H->>DB: SELECT users WHERE email_normalized = :e
    alt inexistente
        H->>H: VerifyHashedPassword(hash fictício)
        H-->>S: 401 auth.invalid_credentials
    else bloqueado/senha errada
        H->>DB: atualiza failed_login_count / lockout_end
        H-->>S: 401 auth.invalid_credentials
    else senha ok, não verificado
        H-->>S: 403 auth.email_not_verified
    else sucesso
        H->>DB: set_config('app.user_id', :uid, true)
        H->>DB: INSERT sessions, refresh_tokens(hash); UPDATE users (zera falhas, rehash?)
        H->>O: audit user.logged_in
        H->>DB: COMMIT
        H-->>S: 200 {user, organizations} + Set-Cookie __Host-nx_at, __Secure-nx_rt, XSRF-TOKEN renovado
    end
```

### 12.2 Refresh e detecção de reuso
```mermaid
sequenceDiagram
    autonumber
    participant S as SPA
    participant H as RefreshHandler
    participant DB as PostgreSQL
    S->>H: POST /api/v1/auth/refresh (cookie RT) + X-XSRF-TOKEN
    H->>DB: SELECT rt JOIN sessions WHERE token_hash = sha256(RT)
    alt desconhecido · sessão revogada/expirada
        H-->>S: 401 auth.session_invalid + limpa cookies
    else não usado
        H->>DB: UPDATE refresh_tokens SET used_at=now WHERE id=:id AND used_at IS NULL
        alt 1 linha afetada (venceu)
            H->>DB: INSERT sucessor; UPDATE rt.replaced_by_id; UPDATE sessions (idle, last_seen)
            H-->>S: 204 + novos cookies
        else 0 linhas (corrida perdida)
            H-->>S: 409 auth.refresh_superseded
        end
    else usado há ≤ 10 s e sucessor não usado
        H-->>S: 409 auth.refresh_superseded
    else usado há > 10 s (REUSO)
        H->>DB: UPDATE sessions SET revoked_at, revoke_reason='refresh_reuse'
        H->>DB: audit user.refresh_reuse_detected + outbox e-mail de alerta
        H->>H: invalida cache de sessão
        H-->>S: 401 auth.session_invalid + limpa cookies
    end
```

### 12.3 Resolução de tenant e autorização de um request
```mermaid
sequenceDiagram
    autonumber
    participant S as SPA
    participant MW as Middlewares
    participant UoW as UnitOfWorkFilter
    participant TR as TenantResolutionFilter
    participant PF as PermissionFilter
    participant H as Handler
    participant DB as PostgreSQL
    S->>MW: PATCH /api/v1/orgs/{orgId}/members/{id} (cookies + XSRF)
    MW->>MW: JWT válido · sessão ativa · rate limit · antiforgery
    MW->>UoW: autenticado
    UoW->>DB: BEGIN; set_config('app.user_id', sub, true)
    UoW->>TR: segue com a transação aberta
    TR->>DB: SELECT membership WHERE organization_id=:orgId AND user_id=:sub AND status<>'Removed'
    Note right of DB: RLS permite: policy memberships_self (user_id = app.user_id)
    alt sem membership · org inexistente/Deleted
        TR-->>S: 404 resource.not_found
    else membership Suspended
        TR-->>S: conforme TEN-002 (acesso negado)
    else Active
        TR->>DB: set_config('app.org_id', :orgId, true)
        TR->>PF: ITenantContext {OrgId, MembershipId, Role}
        PF->>PF: Role → Permission (matriz AUTHZ-001) + regra de recurso (BR-03)
        alt sem permissão
            PF-->>S: 403 authz.forbidden
        else permitido
            PF->>H: executa; consultas filtradas por query filter E por RLS
            H-->>S: 200
        end
    end
    UoW->>DB: COMMIT/ROLLBACK
```
`orgId` na rota é **seletor**. A prova é o membership resolvido para o `sub` do token (BR-11). Um recurso de outra org não é encontrado nem pelo filtro da aplicação nem pelo RLS → 404.

### 12.4 Aceite de convite
```mermaid
sequenceDiagram
    autonumber
    participant S as SPA (/invitations/#token)
    participant H as AcceptInvitationHandler
    participant DB as PostgreSQL
    S->>H: POST /api/v1/invitations/accept {token} (autenticado, e-mail verificado)
    H->>DB: BEGIN; set_config('app.user_id', sub, true)
    H->>DB: SELECT * FROM orgs.resolve_invitation(sha256(token))  -- SECURITY DEFINER
    alt nada retornado
        H-->>S: 400 invitation.invalid
    else (invitation_id, organization_id)
        H->>DB: set_config('app.org_id', organization_id, true)
        H->>DB: SELECT organizations FOR UPDATE; SELECT invitation FOR UPDATE
        H->>H: status Pending? não expirado? e-mail do usuário = e-mail convidado (BR-04)? já é membro?
        alt regra violada
            H-->>S: 4xx invitation.expired / invitation.canceled / invitation.already_used / invitation.email_mismatch
        else ok
            H->>DB: INSERT membership(role do convite); UPDATE invitation → Accepted
            H->>DB: audit member.invitation_accepted + member.joined
            H->>DB: COMMIT
            H-->>S: 200 {organization {id, slug}} → SPA navega para /o/{slug}
        end
    end
```
O token é a **capacidade** que permite estabelecer o contexto da org antes de existir membership. A função `resolve_invitation` devolve só identificadores, nunca dados do convite (05-data-model §4.4). Os códigos de erro finais pertencem a MEM-002.

## 13. Frontend — arquitetura

- **Roteamento:** TanStack Router com rotas file-based e tipadas (ADR-006). Layout `(app)` com `beforeLoad` que garante sessão (chama `/me` via `queryClient.ensureQueryData`). Layout `o/$orgSlug` que resolve slug → `orgId` pela lista de orgs de `/me` (404 se ausente).
- **Cliente HTTP:** `openapi-fetch` tipado pelo `schema.d.ts` gerado (ADR-010), com middlewares: (1) adiciona `X-XSRF-TOKEN` lido do cookie em métodos inseguros; (2) trata `401 auth.token_expired` com refresh single-flight + Web Locks entre abas; (3) trata `409 auth.refresh_superseded` repetindo o request; (4) `auth.session_invalid` limpa o `QueryClient`, publica logout no `BroadcastChannel` e redireciona.
- **Permissões na UI (AUTHZ-003):** a resposta de contexto da org traz `permissions: string[]`; o hook `useCan('members.invite')` controla a exibição. O servidor continua sendo a autoridade.
- **Estados padrão:** cada tela de lista usa `<QueryState>` (loading skeleton, empty, erro com retry). Ações destrutivas usam `<ConfirmDialog>`, e o feedback vem por toast acessível (`aria-live`).

## 14. Observabilidade (resumo; detalhe em OBS-001…003)

OpenTelemetry .NET com instrumentações ASP.NET Core, HttpClient, Npgsql e runtime; `ActivitySource("Nexora")` para handlers e workers; `Meter("Nexora")` para as métricas de NFR-OBS-03; logs via `ILogger` exportados por OTLP e também em JSON no console, com escopo `trace_id`/`span_id`/`user_id`/`org_id`. Localmente, tudo vai para o Aspire Dashboard (ADR-009). Um processador de redação remove atributos sensíveis (`http.request.header.cookie`, `authorization`, query strings com `token`) antes da exportação.

## 15. Rastreabilidade das decisões

| Tema | ADR |
|---|---|
| Monólito modular, módulos, sem MediatR | ADR-001 |
| Autenticação, JWT ES256, uso parcial do Identity | ADR-002 |
| Multi-tenancy, RLS, roles, caminhos cross-tenant | ADR-003 |
| Papéis → permissões | ADR-004 |
| Mesma origem, cookies, CSRF | ADR-005 |
| shadcn/ui + TanStack Router | ADR-006 |
| Outbox transacional | ADR-007 |
| Abstração de pagamento + adaptador Dev | ADR-008 |
| OpenTelemetry + Aspire Dashboard | ADR-009 |
| Cliente TS gerado do OpenAPI | ADR-010 |
