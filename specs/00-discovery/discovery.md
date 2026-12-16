# Nexora — Fase A: Discovery

| Campo | Valor |
|---|---|
| ID | DISC-000 |
| Status | **Aprovado em 2026-12-15 (D-001)**. Documento histórico: as specs são a fonte de verdade. Respostas às dúvidas em `decisions/decision-log.md` (D-002 a D-010). |
| Data | 2026-12-15 |
| Fase | A (Discovery) |
| Próxima fase | B (Specs) — somente após aprovação explícita |

---

## 1. Estado atual do repositório

Inspeção feita em `C:\Users\tulli\Repositórios\nexora`:

- Diretório **vazio**; **não é um repositório git** (nenhum commit, remote, CI ou infraestrutura).
- Nenhuma decisão anterior a herdar. Este documento é o primeiro artefato.

Ferramentas disponíveis na máquina de desenvolvimento:

| Ferramenta | Versão | Observação |
|---|---|---|
| .NET SDK | 10.0.401 (também 8.0 e 9.0) | .NET 10 é LTS (suporte até nov/2028) → **alvo do backend** |
| Node.js | 24.16 | LTS ativo → alvo do frontend |
| npm | 11.13 | |
| Docker | 29.6 | Compose disponível para Postgres, Mailpit, observabilidade |
| git / gh | 2.54 / 2.102 | Para repositório e GitHub Actions |

---

## 2. Visão do produto

**Nexora** é um SaaS multi-tenant onde organizações administram membros, equipes, papéis, configurações e assinatura. O valor de portfólio está em demonstrar, num produto coeso: isolamento entre tenants, autenticação moderna com sessões revogáveis, autorização no servidor, trilha de auditoria, limites de plano, testes, observabilidade e deploy.

### 2.1 Objetivos do Release 1 (R1)

1. Um visitante cria conta (e-mail/senha ou Google), verifica o e-mail e cria sua primeira organização.
2. O Owner convida pessoas, que aceitam e passam a ser membros com um papel.
3. Membros são organizados em equipes; papéis controlam o que cada um pode fazer.
4. Toda mudança relevante gera evento de auditoria consultável.
5. Limites do plano Free são aplicados; upgrade para Paid funciona via adaptador de pagamento de desenvolvimento.
6. Usuário vê e revoga suas sessões/dispositivos.
7. Tudo coberto por testes automatizados e pipeline verde.

### 2.2 Fora do escopo do R1 (proposto)

- Passkeys/WebAuthn (apenas preparar o modelo: `user_credentials` extensível; ver ADR futuro).
- Integração real com Stripe (apenas a abstração + adaptador de dev; Stripe vira adaptador em release posterior).
- SSO corporativo (SAML/OIDC por organização), SCIM.
- Painel de super-admin da plataforma (ver Dúvida Q5).
- MFA/TOTP (candidato a R2; o modelo de sessão não deve impedir).
- Apps móveis, API pública para terceiros, webhooks de saída.
- Internacionalização completa (UI em pt-BR, estrutura pronta para i18n).

---

## 3. Personas

| Persona | Descrição | Objetivos principais |
|---|---|---|
| **Visitante** | Pessoa sem conta | Cadastrar-se, entrar com Google, aceitar convite |
| **Owner** | Responsável legal/financeiro pela organização | Criar org, gerir plano, transferir propriedade, tudo que Admin faz |
| **Admin** | Administra a org no dia a dia | Convidar/suspender/remover membros, mudar papéis (exceto Owner), gerir equipes, ver auditoria |
| **Manager** | Lidera uma ou mais equipes | Gerir membros das equipes que lidera, ver membros |
| **Member** | Participante comum | Ver org, suas equipes e colegas; gerir o próprio perfil e sessões |
| **Convidado** | Recebeu convite por e-mail (com ou sem conta) | Aceitar/recusar convite |
| **Atacante** (anti-persona) | Tenta acessar dados de outra org, enumerar contas, reusar tokens | Usado para derivar cenários de segurança obrigatórios |

Um mesmo usuário pode ter papéis diferentes em organizações diferentes.

---

## 4. Fluxos principais (alto nível)

Cada fluxo vira uma ou mais specs na Fase B, com fluxos alternativos e de erro detalhados.

| ID | Fluxo | Resumo |
|---|---|---|
| F-01 | Cadastro + verificação | Cadastro → e-mail de verificação (token de uso único, expira) → conta ativa. Resposta não revela se o e-mail já existe. |
| F-02 | Login e-mail/senha | Credenciais → sessão criada (access + refresh em cookies HttpOnly) → redireciona para última org usada ou onboarding. |
| F-03 | Login Google (OIDC) | Authorization Code + PKCE via handler oficial do ASP.NET Core → vincula ou cria conta (regras de vinculação em AUTH-005). |
| F-04 | Renovação de sessão | Access expira → `POST /auth/refresh` → rotação do refresh token; reuso detectado revoga a família inteira. |
| F-05 | Recuperação de senha | Solicitação sempre responde igual → link de uso único → nova senha → **todas as sessões revogadas**. |
| F-06 | Onboarding / criar organização | Usuário verificado cria org → vira Owner → plano Free. |
| F-07 | Trocar organização ativa | Seletor lista orgs com membership ativo → navega para `/o/{slug}`; servidor revalida membership a cada request. |
| F-08 | Convidar membro | Admin+ convida e-mail com papel → valida limite de plano → e-mail com link → convite `Pending`. |
| F-09 | Aceitar convite | Link → login/cadastro com o **mesmo e-mail** → membership criado → convite `Accepted`. Expirado/cancelado/usado → erro claro. |
| F-10 | Gerir membros | Mudar papel, suspender, reativar, remover; invariante do último Owner. |
| F-11 | Gerir equipes | CRUD de equipes, adicionar/remover membros, definir líder (Manager). |
| F-12 | Consultar auditoria | Lista paginada (cursor) com filtros por ator, ação, recurso, período. |
| F-13 | Upgrade/downgrade de plano | Checkout no provedor (dev: página simulada) → webhook assinado → assinatura ativa → novos limites. |
| F-14 | Sessões e dispositivos | Lista sessões ativas (dispositivo, IP aproximado, último uso) → revogar uma ou todas as outras. |
| F-15 | Sair da organização / excluir conta | Saída voluntária (bloqueada se último Owner); exclusão de conta com anonimização (LGPD). |

### 4.1 Máquinas de estado identificadas

```mermaid
stateDiagram-v2
    direction LR
    state Convite {
        [*] --> Pending
        Pending --> Accepted: aceito pelo e-mail convidado
        Pending --> Canceled: Admin+ cancela
        Pending --> Expired: expires_at < agora
        Accepted --> [*]
        Canceled --> [*]
        Expired --> [*]
    }
```

```mermaid
stateDiagram-v2
    direction LR
    state Membership {
        [*] --> Active
        Active --> Suspended: Admin+ suspende
        Suspended --> Active: Admin+ reativa
        Active --> Removed: removido / saiu
        Suspended --> Removed
        Removed --> [*]
    }
```

- **Organização:** `Active` → `PendingDeletion` (carência configurável) → `Deleted` (dados anonimizados/expurgados).
- **Assinatura:** `None(Free)` → `Active` → `PastDue` → `Canceled` (volta a Free; excedentes ficam somente-leitura, não são apagados).
- **Sessão:** `Active` → `Revoked` (logout, revogação manual, reset de senha, reuso detectado) | `Expired`.

---

## 5. Regras de negócio já identificadas

| ID | Regra |
|---|---|
| BR-01 | Toda organização tem **pelo menos um** membership `Active` com papel Owner. Nenhuma operação (rebaixar, suspender, remover, sair, excluir conta) pode violar isso. |
| BR-02 | Apenas Owner concede ou retira o papel Owner. Admin não altera Owners. |
| BR-03 | Um ator não pode conceder papel superior ao seu. |
| BR-04 | Convite só é aceito por usuário autenticado cujo e-mail **verificado** é igual ao e-mail convidado (normalizado). |
| BR-05 | Convite expira em 7 dias (configurável); token armazenado apenas como hash; uso único. |
| BR-06 | Não pode existir mais de um convite `Pending` para o mesmo e-mail na mesma org; nem convite para quem já é membro ativo. |
| BR-07 | Limites do plano (membros ativos + convites pendentes, equipes) são verificados no servidor, de forma segura sob concorrência. |
| BR-08 | Downgrade não apaga dados: bloqueia novas criações até ficar dentro do limite. |
| BR-09 | Membro suspenso não acessa a org, mas mantém histórico; sessões continuam válidas para outras orgs. |
| BR-10 | Reset de senha e detecção de reuso de refresh token revogam sessões. |
| BR-11 | `tenant_id`/`orgId` enviado pelo cliente **nunca** prova autorização: o servidor resolve o membership do usuário autenticado. |
| BR-12 | Remoção de membro remove-o das equipes da org e revoga convites que ele emitiu? → **premissa: não revoga convites** (o convite pertence à org). |
| BR-13 | Eventos de webhook são processados no máximo uma vez (chave idempotente = id do evento do provedor). |

---

## 6. Proposta arquitetural inicial

### 6.1 Estilo: monólito modular

Um único deployable ASP.NET Core (API + workers em background), dividido em módulos com fronteiras explícitas e verificadas por testes de arquitetura. Sem microserviços, sem broker de mensagens no R1.

| Módulo | Responsabilidade |
|---|---|
| **Identity** | Usuários, credenciais, verificação de e-mail, reset de senha, login externo, sessões, refresh tokens, proteção contra abuso |
| **Organizations** | Organizações, memberships, convites, papéis, invariante do Owner, resolução de tenant |
| **Teams** | Equipes e membros de equipe |
| **Audit** | Gravação e consulta de eventos de auditoria, retenção |
| **Billing** | Planos, limites, assinaturas, abstração de provedor, webhooks |
| **Notifications** | Envio de e-mail (outbox + worker), templates |
| **SharedKernel / BuildingBlocks** | Tipos base, Result/erros, contexto de tenant, outbox, abstrações de tempo e ID |

Regras de dependência:
- Módulos se comunicam por **contratos públicos** (interfaces/DTOs em `*.Contracts`) ou por **eventos de domínio** in-process; nunca acessam entidades/tabelas de outro módulo.
- Dentro de cada módulo: `Domain` (sem dependências de infraestrutura) ← `Application` ← `Infrastructure`/`Api`. Uma camada por pasta, não um projeto por camada, para evitar explosão de projetos — **um projeto por módulo** + um projeto `Contracts` quando houver consumidores externos.
- Sem MediatR/AutoMapper (passaram a ter licença comercial em 2025); handlers simples e mapeamento explícito.

### 6.2 C4 — Contexto

```mermaid
flowchart LR
    user([Usuário da organização]):::person
    nexora[[Nexora SaaS]]:::system
    google[(Google Identity<br/>OIDC)]:::ext
    email[(Provedor de e-mail<br/>SMTP)]:::ext
    pay[(Provedor de pagamento<br/>dev adapter → Stripe futuro)]:::ext
    otel[(Backend de observabilidade<br/>OTLP)]:::ext

    user -- HTTPS / navegador --> nexora
    nexora -- OIDC Authorization Code + PKCE --> google
    nexora -- envia convites, verificação, reset --> email
    nexora -- checkout / portal --> pay
    pay -- webhooks assinados --> nexora
    nexora -- traces, métricas, logs --> otel

    classDef person fill:#08427b,color:#fff
    classDef system fill:#1168bd,color:#fff
    classDef ext fill:#999,color:#fff
```

### 6.3 C4 — Containers

```mermaid
flowchart TB
    browser([Navegador])
    subgraph nexora [Nexora — mesma origem https://app.dominio]
        spa[SPA React + TS + Vite<br/>arquivos estáticos]
        api[API ASP.NET Core 10<br/>REST + OpenAPI<br/>módulos + workers]
    end
    db[(PostgreSQL 17<br/>schema por módulo)]
    mail[(SMTP<br/>Mailpit local)]
    otel[(Coletor OTLP<br/>Aspire Dashboard local)]

    browser -- HTML/JS --> spa
    browser -- /api/* JSON + cookies HttpOnly --> api
    api -- EF Core / Npgsql --> db
    api -- outbox worker --> mail
    api -- OTLP --> otel
```

**Mesma origem é uma decisão central**: SPA e API servidos sob o mesmo site (proxy do Vite em dev; em produção a API serve os estáticos da SPA ou um proxy reescreve `/api`). Isso torna os cookies first-party e permite `SameSite=Strict/Lax`, evitando CORS com credenciais.

### 6.4 Autenticação (proposta — vira ADR-002)

| Aspecto | Proposta |
|---|---|
| Base | **ASP.NET Core Identity** (hash de senha, lockout, tokens de confirmação/reset, logins externos) |
| Login social | `AddGoogle`/`AddOpenIdConnect` oficiais (Authorization Code + PKCE). **Nenhum fluxo OAuth próprio.** |
| Access token | JWT assinado, **10 min**, em cookie `__Host-nx_at` (`HttpOnly; Secure; SameSite=Lax; Path=/`). Contém apenas `sub`, `sid` (sessão) e `security_stamp` — **sem org/papel** (resolvidos por request). |
| Refresh token | Opaco, 256 bits aleatórios, armazenado **apenas como hash**, em cookie `HttpOnly; Secure; SameSite=Strict; Path=/api/auth/refresh`. Validade deslizante 14 dias, absoluta 30 dias. |
| Rotação | Cada refresh emite um novo token na mesma **família** (= sessão) e marca o anterior como usado. |
| Detecção de reuso | Apresentar token já usado → revoga a família/sessão inteira + evento de auditoria de segurança. Janela de tolerância curta (ex.: 10 s) para requests paralelos legítimos de várias abas — decisão a validar na spec. |
| CSRF | SameSite + **antiforgery do ASP.NET Core** (token em cookie legível + header `X-XSRF-TOKEN` exigido em métodos que mudam estado). |
| Revogação | Logout/revogação marca sessão revogada; access token remanescente expira em ≤10 min; operações sensíveis revalidam a sessão no banco. |
| Nada em localStorage | Tokens nunca acessíveis ao JavaScript. |
| Abuso | Rate limiting nativo do ASP.NET Core (por IP e por conta), lockout progressivo do Identity, respostas e tempos uniformes (anti-enumeração), CAPTCHA (Cloudflare Turnstile, gratuito) como gatilho após N falhas — opcional R1. |
| Passkeys | Modelo `user_credentials` e fluxo de "métodos de login" desenhados para acomodar WebAuthn depois (.NET 10 Identity já tem suporte a passkeys). |

**Alternativas avaliadas:**
- *Sessão server-side pura (cookie de sessão opaco, sem JWT):* mais simples e revogação imediata, mas não atende ao requisito explícito de access curto + refresh com rotação. Fica registrado como alternativa válida no ADR.
- *OpenIddict como authorization server próprio:* robusto, mas pesado para first-party; faz sentido se surgir API pública para terceiros.
- *Identity API endpoints (`MapIdentityApi`):* tokens proprietários sem rotação com detecção de reuso; não atende.
- *Provedor gerenciado (Auth0, Clerk, Neon Auth, Keycloak):* reduz código, mas esconde exatamente as competências que o projeto deve demonstrar; Keycloak adiciona um container pesado.

### 6.5 Multi-tenancy (proposta — vira ADR-003)

**Banco compartilhado, schema compartilhado, coluna `organization_id`**, com duas camadas:

1. **Aplicação (obrigatória):** `ITenantContext` resolvido por request a partir da rota `/api/orgs/{orgId}/...` **e** validado contra o membership ativo do usuário autenticado; EF Core **global query filters** em toda entidade `ITenantScoped`; `SaveChanges` preenche e valida `organization_id`; teste de arquitetura falha se uma entidade tenant-scoped não tiver filtro.
2. **PostgreSQL RLS (defesa em profundidade — recomendada já no R1):** políticas `USING (organization_id = current_setting('app.org_id')::uuid)` nas tabelas de tenant; a API conecta com um role **não-owner** sem `BYPASSRLS`; um interceptor EF executa `set_config('app.org_id', ..., true)` por transação. Operações legitimamente cross-tenant (listar minhas orgs, aceitar convite por token, webhooks, retenção) usam caminhos explícitos e auditados.

| Opção | Prós | Contras |
|---|---|---|
| Só aplicação | Simples, portátil, rápida | Um bug ou `IgnoreQueryFilters()` vaza dados |
| App + RLS | Vazamento exige falha em duas camadas; demonstra competência valorizada | Complexidade com pooling (precisa `SET LOCAL` por transação), migrations com role separado, caminhos cross-tenant explícitos |
| Schema por tenant | Isolamento forte | Migrations N vezes, não escala para muitos tenants free |
| Banco por tenant | Isolamento máximo | Custo e operação incompatíveis com planos gratuitos |

**Por que org na rota e não no token:** troca de org não exige reemitir token; várias abas em orgs diferentes funcionam; URL explícita facilita autorização e cache. O servidor sempre revalida — o `orgId` da rota é *seletor*, não *prova*.

**Recursos inexistentes vs. de outra org:** ambos retornam **404** (não 403), para não revelar existência.

### 6.6 Autorização (proposta — vira ADR-004)

- **Papéis fixos** Owner > Admin > Manager > Member, mapeados em código para um conjunto fechado de **permissões** (`members.invite`, `members.manage`, `teams.manage`, `audit.read`, `billing.manage`, …).
- Endpoints declaram a **permissão**, não o papel → policies do ASP.NET Core + handlers resource-based para regras contextuais (ex.: Manager só gere equipes que lidera).
- Permissões customizadas por membro: **adiadas** (ver Q4). O desenho por permissões permite adicioná-las sem reescrever endpoints.

Matriz preliminar (detalhada em `09-authorization`):

| Capacidade | Owner | Admin | Manager | Member |
|---|:-:|:-:|:-:|:-:|
| Ver org, membros, equipes | ✅ | ✅ | ✅ | ✅ |
| Editar dados da org | ✅ | ✅ | — | — |
| Convidar / cancelar convite | ✅ | ✅ | — | — |
| Mudar papel (até Admin) | ✅ | ✅ | — | — |
| Conceder/retirar Owner, transferir propriedade | ✅ | — | — | — |
| Suspender / remover membro (não-Owner) | ✅ | ✅ | — | — |
| Criar / excluir equipe | ✅ | ✅ | — | — |
| Gerir membros de equipe | ✅ | ✅ | só equipes que lidera | — |
| Ver auditoria | ✅ | ✅ | — | — |
| Ver / alterar plano | ✅ | ver | — | — |
| Excluir organização | ✅ | — | — | — |
| Sair da org | ✅* | ✅ | ✅ | ✅ |

\* exceto se for o último Owner.

### 6.7 Dados (esboço — detalhado em `05-data-model`)

```mermaid
erDiagram
    USERS ||--o{ USER_LOGINS : "logins externos"
    USERS ||--o{ SESSIONS : possui
    SESSIONS ||--o{ REFRESH_TOKENS : "família"
    USERS ||--o{ MEMBERSHIPS : participa
    ORGANIZATIONS ||--o{ MEMBERSHIPS : tem
    ORGANIZATIONS ||--o{ INVITATIONS : emite
    ORGANIZATIONS ||--o{ TEAMS : tem
    TEAMS ||--o{ TEAM_MEMBERS : contém
    MEMBERSHIPS ||--o{ TEAM_MEMBERS : "é"
    PLANS ||--o{ ORGANIZATIONS : "plano atual"
    ORGANIZATIONS ||--o| SUBSCRIPTIONS : tem
    ORGANIZATIONS ||--o{ AUDIT_EVENTS : registra
    WEBHOOK_EVENTS }o--|| SUBSCRIPTIONS : atualiza
```

Convenções propostas: IDs **UUIDv7** (`Guid.CreateVersion7()`, ordenáveis); `snake_case` no banco; schema por módulo (`identity`, `orgs`, `teams`, `audit`, `billing`, `infra`); `created_at`/`updated_at` em UTC (`timestamptz`); exclusão lógica só onde há regra de negócio (memberships, orgs); concorrência otimista via `xmin`; tabela `infra.outbox_messages` para e-mails e efeitos colaterais.

**Consistência transacional:** a operação de negócio, seu evento de auditoria e as mensagens de outbox são gravados **na mesma transação**. Invariantes sob concorrência (último Owner, limites de plano) usam lock da linha da organização (`SELECT … FOR UPDATE`) dentro da transação.

### 6.8 Frontend

| Decisão | Proposta | Alternativas |
|---|---|---|
| Componentes | **shadcn/ui** (Radix UI + Tailwind CSS v4): primitives acessíveis (WAI-ARIA, foco, teclado), código versionado no repo, visual consistente | Mantine (mais pronto, menos controle), MUI (pesado, estética marcada), React Aria Components (excelente a11y, mais trabalho visual) |
| Roteamento | **TanStack Router** (rotas tipadas, loaders integrados ao TanStack Query, `/o/$orgSlug/...`) | React Router v7 |
| Estado remoto | TanStack Query | — (requisito) |
| Formulários | React Hook Form + Zod | — (requisito) |
| Cliente da API | **openapi-typescript + openapi-fetch** gerados do OpenAPI do backend; CI falha se o cliente gerado divergir | Orval, Kiota |
| Testes | Vitest + RTL + MSW; `axe-core` (vitest-axe / @axe-core/playwright); Playwright E2E | — |

### 6.9 Backend — bibliotecas

ASP.NET Core 10 (Minimal APIs agrupadas por módulo), EF Core 10 + Npgsql, OpenAPI nativo (`Microsoft.AspNetCore.OpenApi`) + Scalar como UI, FluentValidation (ou validação nativa do .NET 10), `ProblemDetails` (RFC 9457) para erros, OpenTelemetry .NET, `TimeProvider` para tempo testável.

Testes: xUnit v3, **Testcontainers (PostgreSQL real)**, Respawn para limpeza, `WebApplicationFactory`, NetArchTest para fronteiras, Shouldly (FluentAssertions v8 passou a ser comercial).

### 6.10 Erros e contratos

- REST, prefixo `/api/v1` (versionamento por URL apenas quando quebrar contrato).
- Erros sempre `application/problem+json` com `type`, `title`, `status`, `detail`, `traceId` e `code` estável (ex.: `org.last_owner`, `plan.limit_reached`, `invitation.expired`); validação com `errors` por campo.
- Paginação por **cursor** (keyset) em listas potencialmente grandes (auditoria, membros); `limit` máximo 100.
- `Idempotency-Key` aceito em POSTs sensíveis (criar org, convidar, checkout).

### 6.11 Observabilidade

- OpenTelemetry: traces (ASP.NET Core, HttpClient, Npgsql/EF), métricas (runtime, HTTP, de negócio: logins falhos, refresh reuse, convites enviados), logs estruturados JSON com `trace_id`/`span_id` como correlation ID.
- Local: **.NET Aspire Dashboard** standalone (um container, OTLP, gratuito). Alternativa: `grafana/otel-lgtm`.
- Produção (gratuito): Grafana Cloud Free via OTLP — limites a verificar.
- Health checks: `/health/live` (processo) e `/health/ready` (Postgres, migrations aplicadas).
- Nunca logar senhas, tokens, cookies, headers `Authorization`/`Cookie`; e-mails mascarados.

### 6.12 Redis

**Não entra no R1.** Casos que o justificariam depois: rate limiting distribuído com múltiplas instâncias, cache de membership/permissões sob carga, lista de revogação de sessões. Até lá: rate limiter em memória (instância única) e consultas indexadas.

### 6.13 Ambientes e hospedagem

| Camada | Local (garantido) | Hospedagem gratuita possível* | Limitações relevantes* |
|---|---|---|---|
| API + SPA (mesma origem) | Docker Compose | Render (free web service), Koyeb (free instance), Azure App Service F1 | Render hiberna após inatividade (cold start ~30–60 s); F1 tem cota diária de CPU e sem always-on; instância única → rate limit em memória ok |
| PostgreSQL | Container `postgres:17` | Neon Free, Supabase Free | Neon: armazenamento pequeno e autosuspend (latência no primeiro acesso); Supabase pausa projetos inativos; Render Postgres free expira |
| E-mail | Mailpit (captura tudo) | Resend / Brevo free tier | Cotas diárias/mensais; exige domínio verificado para boa entregabilidade |
| Observabilidade | Aspire Dashboard | Grafana Cloud Free | Retenção e volume limitados |
| CI | — | GitHub Actions | Minutos gratuitos ilimitados em repo público; limitados em privado |
| Pagamento | Adaptador de dev | Stripe test mode (futuro) | — |

\* Ofertas gratuitas mudam com frequência; **revalidar na Fase H** antes de qualquer compromisso. Nenhum serviço pago é necessário para R1.

---

## 7. LGPD — mapeamento inicial

| Dado pessoal | Onde | Finalidade | Base legal provável** | Retenção proposta |
|---|---|---|---|---|
| Nome, e-mail | `users` | Conta e comunicação do serviço | Execução de contrato | Enquanto a conta existir |
| Hash de senha | `users` | Autenticação | Execução de contrato | Enquanto a conta existir |
| ID externo Google | `user_logins` | Login social | Execução de contrato | Até desvincular/excluir |
| IP, user agent | `sessions` | Segurança, gestão de dispositivos | Legítimo interesse | 90 dias após fim da sessão |
| E-mail convidado | `invitations` | Enviar convite | Legítimo interesse do controlador (org) | 30 dias após estado final |
| Ator, IP em eventos | `audit_events` | Segurança e prestação de contas | Legítimo interesse | Por plano (Free 30 d, Paid 365 d) |
| Dados de cobrança | Provedor de pagamento | Faturamento | Execução de contrato / obrigação legal | Não armazenados na Nexora além de IDs |

Direitos a suportar no R1: **exportação** dos dados do usuário (JSON) e **exclusão de conta** com anonimização (`actor` dos eventos de auditoria vira pseudônimo; exclusão bloqueada se o usuário for o único Owner de org com outros membros).

\*\* Classificação técnica preliminar. **Não constitui parecer jurídico nem afirmação de conformidade.**

---

## 8. Requisitos não funcionais — metas iniciais

| Categoria | Meta proposta (validada na Fase B) |
|---|---|
| Segurança | OWASP ASVS nível 2 como referência para autenticação e sessão; 100% dos endpoints de tenant com teste de isolamento |
| Performance | p95 < 300 ms para leituras paginadas com 10k membros / 1M eventos de auditoria em ambiente local de referência |
| Acessibilidade | WCAG 2.2 AA nos fluxos críticos; zero violações *serious/critical* do axe |
| Responsividade | 360 px a desktop |
| Disponibilidade | Sem SLA no free tier; API stateless, migrations idempotentes, retries com backoff no worker de outbox |
| Recuperação | Backups do provedor do banco; procedimento de restore documentado |
| Manutenibilidade | Fronteiras de módulo verificadas por testes; análise estática sem warnings novos |
| Migrations | Expand/contract para mudanças incompatíveis; migration testada no CI contra Postgres real; bundle de migration aplicado antes do deploy |

---

## 9. Premissas (registradas para não bloquear)

| ID | Premissa |
|---|---|
| P-01 | Monorepo único (`backend/`, `frontend/`, `specs/`, `infra/`, `.github/`). |
| P-02 | Specs e UI em **pt-BR**; código, identificadores, commits e contratos de API em **inglês**. |
| P-03 | SDD com **Markdown puro + templates** no próprio repo (sem ferramenta como Spec Kit), rastreabilidade via `specs/traceability.md`. |
| P-04 | Diagramas em **Mermaid** dentro do Markdown (renderizam no GitHub). |
| P-05 | Repositório no GitHub (público ou privado — impacta minutos de CI). |
| P-06 | Um domínio permite servir SPA e API na mesma origem em produção. |
| P-07 | Credenciais do Google OAuth serão criadas pelo dono do projeto; sem elas, o login Google fica desabilitado por feature flag e os testes usam um IdP OIDC fake local. |
| P-08 | Limites iniciais: **Free** = 5 membros, 2 equipes, auditoria 30 dias; **Paid** = 100 membros, 50 equipes, auditoria 365 dias. Valores em tabela, não em código. |
| P-09 | Uma organização tem uma assinatura; cobrança por organização, não por usuário. |
| P-10 | Exclusão de organização tem carência de 14 dias antes do expurgo. |
| P-11 | Usuário sem e-mail verificado pode logar, mas não pode criar org nem aceitar convite. |
| P-12 | Slug de organização único globalmente, editável, usado na URL do frontend; a API usa o `orgId` (UUID). |

---

## 10. Riscos

| ID | Risco | Prob. | Impacto | Mitigação |
|---|---|:-:|:-:|---|
| R-01 | Vazamento entre tenants por consulta sem filtro | M | Alto | Query filters + RLS + teste de arquitetura + suíte de isolamento por endpoint |
| R-02 | RLS + pool de conexões vaza contexto entre requests | M | Alto | `set_config(..., true)` só dentro de transação; teste de concorrência específico |
| R-03 | Falsos positivos de reuso de refresh (várias abas renovando ao mesmo tempo) derrubam sessões | A | Médio | Coordenação entre abas no frontend (BroadcastChannel/lock) + janela de tolerância curta no servidor |
| R-04 | Account takeover via vinculação automática Google ↔ conta local | M | Alto | Vincular automaticamente só se o e-mail for verificado em ambos os lados; caso contrário exigir login na conta existente |
| R-05 | Corrida em limites de plano / último Owner | M | Médio | Lock pessimista na linha da org + testes de concorrência |
| R-06 | Escopo grande para um único desenvolvedor | A | Alto | Milestones verticais pequenas; R1 enxuto; itens marcados como R2 |
| R-07 | Free tiers mudam ou hibernam (cold start, expiração de banco) | A | Médio | Deploy reproduzível via container; documentar alternativa; smoke test pós-deploy |
| R-08 | Entregabilidade de e-mail (convites caindo em spam) | M | Médio | Domínio com SPF/DKIM; Mailpit em dev; reenvio de convite |
| R-09 | Licenciamento de bibliotecas .NET (MediatR, AutoMapper, FluentAssertions viraram comerciais) | — | Baixo | Já evitadas na proposta |
| R-10 | Testes E2E instáveis | M | Médio | Dados semeados por API, seletores por papel/label acessível, sem `sleep`, retries só em CI com relatório |
| R-11 | Dados pessoais em logs/traces | M | Alto | Redação centralizada, testes que procuram tokens/e-mails em logs |

---

## 11. Dúvidas para o dono do produto

Ordenadas por impacto. As que têm premissa podem ser respondidas depois; as marcadas **🔴** afetam a arquitetura.

| ID | Dúvida | Recomendação |
|---|---|---|
| **Q1 🔴** | RLS do PostgreSQL já no R1 ou só isolamento na aplicação (RLS depois)? | **RLS no R1**: custo menor agora que depois, e é diferencial de portfólio |
| **Q2 🔴** | Aceita o modelo **mesma origem** (SPA e API sob o mesmo domínio) em produção? Isso define a estratégia de cookies/CSRF. Há domínio disponível? | Sim, mesma origem |
| **Q3** | "Projetos" aparecem no objetivo, mas não no escopo funcional. Entram no R1? | Incluir um módulo **Projects mínimo** (CRUD + vínculo a equipe) como recurso de negócio tenant-scoped que exercita isolamento e permissões — ou deixar para R2 |
| **Q4** | Permissões customizadas por membro no R1? | **Não**: papéis fixos + permissões em código; extensível depois |
| **Q5** | Precisa de um painel de **operador da plataforma** (super-admin) no R1? | Não; operações via scripts/admin CLI documentados |
| **Q6** | Confirma os limites de plano da premissa P-08 e que Paid é um plano único (sem tiers/assentos)? | Plano Paid único |
| **Q7** | Biblioteca de componentes: shadcn/ui (recomendada) ou prefere Mantine/MUI? Roteador: TanStack Router ou React Router? | shadcn/ui + TanStack Router |
| **Q8** | Repositório público ou privado no GitHub? | Público (portfólio + CI gratuito ilimitado) |
| **Q9** | Algum destino de hospedagem preferido (ex.: Azure por familiaridade) ou priorizar custo zero? | Custo zero: Render/Koyeb + Neon |
| **Q10** | MFA/TOTP é desejado no R1 ou R2? | R2 |

---

## 12. Índice de especificações proposto

Convenção de IDs: `<ÁREA>-<NNN>` (ex.: `AUTH-003`). Requisitos dentro da spec: `AUTH-003.FR-02`, critérios de aceite: `AUTH-003.AC-05`. Cada spec de funcionalidade segue o template obrigatório (objetivo, contexto, atores, pré-condições, FR, regras, NFR, fluxos, erros, critérios de aceite, contratos, dados, segurança, testes, dependências/riscos).

```
specs/
  README.md                       índice, convenções, status de cada spec
  traceability.md                 requisito → spec → tarefa → implementação → teste
  decisions/                      ADRs (ADR-001 …) e log de mudanças de escopo
  _templates/                     feature-spec.md, adr.md, nfr.md
  00-discovery/                   DISC-000 (este documento)
  00-product-overview/            visão, objetivos, escopo R1/R2, glossário
  01-personas-and-flows/          personas, jornadas F-01…F-15, máquinas de estado
  02-functional-requirements/     catálogo consolidado de FRs e regras BR-xx
  03-non-functional-requirements/ NFR-SEC, NFR-PERF, NFR-A11Y, NFR-OBS, NFR-LGPD …
  04-architecture/                C4 contexto/containers/componentes, módulos, dependências, convenções
  05-data-model/                  ERD, tabelas, índices, migrations, seed e dados demo
  06-authentication/              AUTH-001 cadastro · 002 verificação · 003 login/logout
                                  004 recuperação de senha · 005 login Google
                                  006 sessões e refresh (rotação/reuso) · 007 anti-abuso
                                  008 gestão de dispositivos · 009 (futuro) passkeys
  07-tenancy/                     TEN-001 criar org · 002 resolução de tenant e isolamento
                                  003 trocar org ativa · 004 configurações da org · 005 exclusão de org
  08-members-and-teams/           MEM-001 convites · 002 aceitar convite · 003 gerir membros
                                  004 invariante do Owner/transferência · 005 sair da org
                                  TEAM-001 equipes · TEAM-002 membros de equipe
  09-authorization/               AUTHZ-001 papéis e matriz · 002 aplicação no backend · 003 UI condicional
  10-audit/                       AUD-001 gravação · 002 consulta · 003 retenção
  11-plans-and-billing/           BIL-001 planos e limites · 002 abstração de provedor
                                  003 webhooks (assinatura + idempotência) · 004 adaptador dev
  12-api-contracts/               convenções REST, ProblemDetails, catálogo de códigos de erro, paginação
  13-observability/               OBS-001 logs/traces/métricas · 002 health checks · 003 redação de dados
  14-testing/                     estratégia, pirâmide, suíte de segurança obrigatória, dados de teste
  15-deployment/                  ambientes, CI/CD, secrets, migrations em deploy, runbook
  16-privacy-lgpd/                PRIV-001 inventário de dados · 002 exportação · 003 exclusão de conta
  17-ui-ux/                       UX-001 design system · telas, estados (loading/empty/erro), a11y
```

### ADRs previstos

| ADR | Tema |
|---|---|
| ADR-001 | Monólito modular e fronteiras de módulo |
| ADR-002 | Modelo de autenticação (cookies HttpOnly, JWT curto, refresh opaco com rotação) |
| ADR-003 | Estratégia de multi-tenancy (tenant_id + query filters + RLS) |
| ADR-004 | Autorização por papéis fixos → permissões |
| ADR-005 | Mesma origem SPA/API e proteção CSRF |
| ADR-006 | Biblioteca de componentes e roteador do frontend |
| ADR-007 | Outbox transacional para e-mails e efeitos colaterais (sem broker) |
| ADR-008 | Abstração de pagamento e adaptador de desenvolvimento |
| ADR-009 | Observabilidade com OpenTelemetry e backends locais/gratuitos |
| ADR-010 | Geração de cliente TypeScript a partir do OpenAPI |

---

## 13. Roadmap preliminar (detalhado na Fase D)

Incrementos verticais; cada um só fecha com spec, testes e pipeline verdes.

| Milestone | Conteúdo |
|---|---|
| M0 Fundação | git, monorepo, solução .NET, Vite app, Compose (Postgres, Mailpit, Aspire Dashboard), CI (build, lint, testes, audit de dependências), health checks, OTel básico |
| M1 Identidade básica | Cadastro, verificação, login/logout, cookies, CSRF, reset de senha, anti-abuso |
| M2 Sessões | Refresh com rotação e reuso, lista/revogação de sessões |
| M3 Tenancy | Criar org, resolução de tenant, query filters + RLS, seletor de org, suíte de isolamento |
| M4 Membros e convites | Convites (estado completo), aceitar, gerir membros, invariante do Owner |
| M5 Autorização | Matriz completa aplicada e testada; UI condicional |
| M6 Equipes | Equipes e membros de equipe, papel Manager |
| M7 Auditoria | Gravação transacional, consulta paginada, retenção |
| M8 Planos e billing | Limites, abstração, adaptador dev, webhooks idempotentes |
| M9 Login Google | OIDC + regras de vinculação |
| M10 LGPD | Exportação e exclusão de conta |
| M11 Release | Hardening, E2E completo, deploy, smoke tests, runbook |

---

## 14. Próximo passo

Aguardando **aprovação explícita** desta proposta e respostas (ao menos Q1 e Q2) para iniciar a **Fase B — Specs**, começando por `00-product-overview`, templates, `04-architecture`/ADRs base e `06-authentication`.
