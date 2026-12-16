# DATA-000 — Modelo de dados, RLS e migrations

| Campo | Valor |
|---|---|
| ID | DATA-000 |
| Status | Em revisão (Fase C) |
| Última revisão | 2026-12-15 |
| ADRs | ADR-003 (tenancy/RLS), ADR-002 (identidade), ADR-007 (outbox) |
| Specs | AUTH-001…008, TEN, MEM, TEAM, AUD, BIL, PRIV (os nomes de colunas de specs posteriores prevalecem quando divergirem; esta spec é ajustada junto) |

## 1. Convenções

| Tema | Regra |
|---|---|
| SGBD | PostgreSQL **18** (`uuidv7()` nativo, disponível também para defaults; a aplicação gera IDs com `Guid.CreateVersion7`) |
| Nomes | `snake_case`; tabelas no plural; schema por módulo: `identity`, `orgs`, `teams`, `audit`, `billing`, `infra` |
| Chaves | `id uuid` UUIDv7, gerado na aplicação (`IIdGenerator`), ordenável por tempo |
| Datas | `timestamptz`, sempre UTC; `created_at`/`updated_at` preenchidos pela aplicação via `TimeProvider` |
| Enums | `text` + `CHECK (col IN (...))` (evita migrations de `ALTER TYPE`); mapeados para enums C# por conversão |
| Concorrência | Coluna de sistema `xmin` como token otimista (EF `IsRowVersion()` com Npgsql) nas entidades editáveis |
| Tenant | Toda tabela de dados de tenant tem `organization_id uuid NOT NULL`. Índices compostos começam por `organization_id` (NFR-PERF-04) |
| Integridade cross-tenant | Relações entre tabelas de tenant usam **FK composta** `(organization_id, x_id)`, o que impede no banco ligar entidades de orgs diferentes |
| Exclusão | Física por padrão. Lógica só onde há regra: `memberships` (estado `Removed`), `organizations` (`PendingDeletion`/`Deleted`), `teams` (`deleted_at`), `users` (`Deleted` + anonimização) |
| Segredos | Tokens só como `bytea` SHA-256 (32 bytes, `CHECK (octet_length(token_hash) = 32)`); senhas só como hash PBKDF2 |
| Texto | E-mail original em `email`, comparação por `email_normalized` (BR-14); sem `citext` |
| JSON | `jsonb` só para metadados (auditoria, outbox), com `CHECK (pg_column_size(metadata) <= 8192)` |

## 2. ERD

```mermaid
erDiagram
    IDENTITY_USERS ||--o{ IDENTITY_USER_TOKENS : "verificação/reset"
    IDENTITY_USERS ||--o{ IDENTITY_USER_EXTERNAL_LOGINS : "logins externos"
    IDENTITY_USERS ||--o{ IDENTITY_SESSIONS : possui
    IDENTITY_SESSIONS ||--o{ IDENTITY_REFRESH_TOKENS : "família"
    IDENTITY_USERS ||--o{ ORGS_MEMBERSHIPS : participa
    ORGS_ORGANIZATIONS ||--o{ ORGS_MEMBERSHIPS : tem
    ORGS_ORGANIZATIONS ||--o{ ORGS_INVITATIONS : emite
    ORGS_MEMBERSHIPS ||--o{ ORGS_INVITATIONS : "convidado por"
    ORGS_ORGANIZATIONS ||--o{ TEAMS_TEAMS : tem
    TEAMS_TEAMS ||--o{ TEAMS_TEAM_MEMBERS : contém
    ORGS_MEMBERSHIPS ||--o{ TEAMS_TEAM_MEMBERS : "é membro"
    BILLING_PLANS ||--o{ BILLING_SUBSCRIPTIONS : define
    ORGS_ORGANIZATIONS ||--|| BILLING_SUBSCRIPTIONS : "assinatura"
    ORGS_ORGANIZATIONS ||--o{ BILLING_CHECKOUT_SESSIONS : inicia
    ORGS_ORGANIZATIONS ||--o{ AUDIT_AUDIT_EVENTS : registra
    IDENTITY_USERS ||--o{ AUDIT_AUDIT_EVENTS : "ator/sujeito"
    BILLING_WEBHOOK_EVENTS }o--o| BILLING_SUBSCRIPTIONS : atualiza
    INFRA_OUTBOX_MESSAGES }o--o| ORGS_ORGANIZATIONS : "contexto"
    IDENTITY_USERS ||--o{ INFRA_IDEMPOTENCY_KEYS : usa
```

## 3. Tabelas

Legenda: **PK** chave primária · **FK** chave estrangeira · **UQ** único · **IX** índice · **CK** check · `?` = anulável.

### 3.1 Schema `identity` (sem RLS: dados globais do usuário, acessados sempre com filtro por `user_id`/token)

#### `identity.users`
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK |
| email | text | NOT NULL, ≤ 254 |
| email_normalized | text | NOT NULL, **UQ** |
| email_verified | boolean | NOT NULL default false |
| password_hash | text? | nulo para conta só-Google (AUTH-009.C-01) |
| display_name | text | NOT NULL, 1–100 |
| security_stamp | text | NOT NULL; trocado em reset/troca de senha |
| status | text | CK `IN ('PendingVerification','Active','Deleted')` |
| failed_login_count | int | NOT NULL default 0 |
| lockout_end | timestamptz? | |
| lockout_count | int | NOT NULL default 0 (progressão AUTH-007.FR-02) |
| lockout_notified_at | timestamptz? | |
| terms_version | text | NOT NULL |
| terms_accepted_at | timestamptz | NOT NULL |
| last_active_organization_id | uuid? | FK → `orgs.organizations(id)` ON DELETE SET NULL (TEN-003); a FK entra no M3 com o schema `orgs` (D-035) |
| created_at / updated_at | timestamptz | NOT NULL |
| deleted_at | timestamptz? | PRIV-003 |

IX: `(status, created_at) WHERE status = 'PendingVerification'` (expurgo). CK: `status <> 'Active' OR email_verified`.

#### `identity.user_tokens`
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK |
| user_id | uuid | FK → users ON DELETE CASCADE |
| purpose | text | CK `IN ('EmailVerification','PasswordReset')` |
| token_hash | bytea | **UQ**, 32 bytes |
| expires_at | timestamptz | NOT NULL |
| consumed_at | timestamptz? | |
| created_at | timestamptz | NOT NULL |

IX: `(user_id, purpose) WHERE consumed_at IS NULL`; `(expires_at)` para limpeza.

#### `identity.user_external_logins`
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK |
| user_id | uuid | FK → users ON DELETE CASCADE |
| provider | text | CK `IN ('google')` |
| provider_subject | text | NOT NULL |
| email_at_link | text | NOT NULL |
| created_at | timestamptz | NOT NULL |

UQ: `(provider, provider_subject)`; UQ: `(user_id, provider)`.

#### `identity.sessions`
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK (= claim `sid`) |
| user_id | uuid | FK → users ON DELETE CASCADE |
| auth_method | text | CK `IN ('password','google')` (extensível: `passkey`) |
| device_label | text | NOT NULL |
| user_agent | text? | ≤ 512; anulado após 90 d |
| created_ip / last_ip | inet? | anulados após 90 d do encerramento |
| created_at / last_seen_at | timestamptz | NOT NULL |
| idle_expires_at / absolute_expires_at | timestamptz | NOT NULL; CK `idle_expires_at <= absolute_expires_at` |
| revoked_at | timestamptz? | |
| revoke_reason | text? | CK `IN ('logout','user_revoked','password_reset','password_changed','refresh_reuse','session_limit','account_deleted')` |

IX: `(user_id, last_seen_at DESC) WHERE revoked_at IS NULL`; `(absolute_expires_at)`. CK: `(revoked_at IS NULL) = (revoke_reason IS NULL)`.

#### `identity.refresh_tokens`
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK |
| session_id | uuid | FK → sessions ON DELETE CASCADE |
| token_hash | bytea | **UQ**, 32 bytes |
| created_at | timestamptz | NOT NULL |
| used_at | timestamptz? | atualização condicional `WHERE used_at IS NULL` |
| replaced_by_id | uuid? | FK → refresh_tokens(id) ON DELETE SET NULL |

IX: `(session_id)`; UQ parcial: `(session_id) WHERE used_at IS NULL`, que garante no banco **um único token vivo por família**.

### 3.2 Schema `orgs` (RLS)

#### `orgs.organizations`
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK |
| name | text | NOT NULL, 2–100 |
| slug | text | **UQ**; CK `slug ~ '^[a-z0-9](?:[a-z0-9-]{1,46})[a-z0-9]$'` (BR-16); palavras reservadas validadas na aplicação |
| status | text | CK `IN ('Active','PendingDeletion','Deleted')` |
| deletion_requested_at | timestamptz? | |
| deletion_scheduled_for | timestamptz? | CK `(status = 'PendingDeletion') = (deletion_scheduled_for IS NOT NULL)` |
| created_by_user_id | uuid | FK → `identity.users(id)` |
| created_at / updated_at | timestamptz | NOT NULL |
| xmin | (sistema) | concorrência otimista |

Os campos de configuração básica (TEN-004) entram aqui. A lista exata é definida por TEN-004 (ex.: `description`, `timezone`, `locale`).

#### `orgs.memberships`
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK |
| organization_id | uuid | FK → organizations ON DELETE CASCADE |
| user_id | uuid | FK → `identity.users(id)` |
| role | text | CK `IN ('Owner','Admin','Manager','Member')` |
| status | text | CK `IN ('Active','Suspended','Removed')` |
| joined_at | timestamptz | NOT NULL |
| suspended_at / removed_at | timestamptz? | coerentes com `status` (CK) |
| removal_reason | text? | CK `IN ('removed','left','account_deleted','organization_deleted')` |
| invitation_id | uuid? | convite de origem |
| created_at / updated_at | timestamptz | NOT NULL |
| xmin | (sistema) | |

UQ: `(organization_id, id)` (alvo de FKs compostas). UQ parcial: `(organization_id, user_id) WHERE status <> 'Removed'`. IX: `(organization_id, status, role)`; `(user_id) WHERE status <> 'Removed'`.

#### `orgs.invitations`
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK |
| organization_id | uuid | FK → organizations ON DELETE CASCADE |
| email / email_normalized | text | NOT NULL |
| role | text | CK `IN ('Admin','Manager','Member')`. O papel Owner não é convidável; vem por transferência (MEM-004). Ajustável por MEM-001 |
| token_hash | bytea | **UQ**, 32 bytes; trocado no reenvio |
| status | text | CK `IN ('Pending','Accepted','Declined','Canceled','Expired')` |
| expires_at | timestamptz | NOT NULL |
| invited_by_membership_id | uuid | FK composta `(organization_id, invited_by_membership_id)` → memberships(organization_id, id) |
| accepted_by_user_id | uuid? | FK → `identity.users(id)` |
| accepted_at / declined_at / canceled_at | timestamptz? | |
| canceled_by_membership_id | uuid? | FK composta |
| send_count | int | NOT NULL default 1 |
| last_sent_at | timestamptz | NOT NULL |
| created_at / updated_at | timestamptz | NOT NULL |
| xmin | (sistema) | |

UQ parcial: `(organization_id, email_normalized) WHERE status = 'Pending'` (BR-06). IX: `(organization_id, status, created_at DESC)`; `(email_normalized) WHERE status = 'Pending'` (convites pendentes do usuário); `(expires_at) WHERE status = 'Pending'`.

### 3.3 Schema `teams` (RLS)

#### `teams.teams`
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK |
| organization_id | uuid | FK → `orgs.organizations` ON DELETE CASCADE |
| name | text | NOT NULL, 1–80 |
| description | text? | ≤ 500 |
| created_by_membership_id | uuid | FK composta → `orgs.memberships(organization_id, id)` |
| created_at / updated_at | timestamptz | NOT NULL |
| deleted_at | timestamptz? | |
| xmin | (sistema) | |

UQ: `(organization_id, id)`. UQ parcial: `(organization_id, lower(name)) WHERE deleted_at IS NULL`. IX: `(organization_id, deleted_at, name)`.

#### `teams.team_members`
| Coluna | Tipo | Regras |
|---|---|---|
| organization_id | uuid | NOT NULL |
| team_id | uuid | FK composta `(organization_id, team_id)` → teams(organization_id, id) ON DELETE CASCADE |
| membership_id | uuid | FK composta `(organization_id, membership_id)` → `orgs.memberships(organization_id, id)` |
| is_lead | boolean | NOT NULL default false |
| added_by_membership_id | uuid | FK composta |
| added_at | timestamptz | NOT NULL |

PK: `(team_id, membership_id)`. IX: `(organization_id, membership_id)` (equipes de um membro; remoção em BR-12).

### 3.4 Schema `audit` (RLS, append-only)

#### `audit.audit_events`
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK (UUIDv7 → ordem temporal) |
| scope | text | CK `IN ('organization','user')` |
| organization_id | uuid? | NOT NULL quando `scope='organization'` (CK); **sem FK** (o evento sobrevive ao expurgo da org até a retenção) |
| subject_user_id | uuid? | NOT NULL quando `scope='user'` (CK) |
| actor_type | text | CK `IN ('user','system','payment_provider')` |
| actor_user_id | uuid? | sem FK (o usuário pode ser anonimizado, mas nunca apagado fisicamente enquanto houver eventos) |
| actor_display | text? | ≤ 100; nome do ator no momento do evento (D-034) |
| action | text | ex.: `member.role_changed`; CK `action ~ '^[a-z_]+\.[a-z_]+$'` |
| resource_type | text | NOT NULL |
| resource_id | text? | |
| occurred_at | timestamptz | NOT NULL |
| ip | inet? | apagado pela retenção |
| trace_id | text? | correlação com telemetria |
| metadata | jsonb | NOT NULL default `'{}'`; ≤ 8 KB; **sem** dados sensíveis (lista de bloqueio validada em AUD-001) |

IX: `(organization_id, occurred_at DESC, id DESC)` (cursor); `(organization_id, action, occurred_at DESC)`; `(organization_id, actor_user_id, occurred_at DESC)`; `(organization_id, resource_type, resource_id)`; `(subject_user_id, occurred_at DESC) WHERE scope = 'user'`.

Grants: `nexora_app` tem só `INSERT, SELECT`; `UPDATE/DELETE` só para `nexora_system` (retenção). Particionamento mensal fica registrado como evolução futura; o volume de NFR-PERF-01 (1 M/org) é atendido por índices.

### 3.5 Schema `billing`

#### `billing.plans` (global, sem RLS, somente leitura para a app)
| Coluna | Tipo | Regras |
|---|---|---|
| id | text | PK (`free`, `paid`) |
| name | text | NOT NULL |
| max_members | int | NOT NULL, CK > 0 |
| max_teams | int | NOT NULL, CK > 0 |
| audit_retention_days | int | NOT NULL, CK > 0 |
| is_active | boolean | NOT NULL |
| created_at / updated_at | timestamptz | NOT NULL |

Os valores iniciais (P-08) são inseridos por **migration de dados** (são configuração de produto, não seed de demo).

#### `billing.subscriptions` (RLS)
| Coluna | Tipo | Regras |
|---|---|---|
| organization_id | uuid | PK, FK → `orgs.organizations` ON DELETE CASCADE |
| plan_id | text | FK → plans |
| status | text | CK `IN ('Free','Active','PastDue','Canceled')` |
| provider | text? | `dev` \| `stripe` |
| provider_customer_id | text? | |
| provider_subscription_id | text? | UQ parcial `WHERE provider_subscription_id IS NOT NULL` |
| current_period_end | timestamptz? | |
| cancel_at_period_end | boolean | NOT NULL default false |
| last_provider_event_at | timestamptz? | descarta eventos fora de ordem (BIL-003) |
| created_at / updated_at | timestamptz | NOT NULL |
| xmin | (sistema) | |

#### `billing.checkout_sessions` (RLS)
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK |
| organization_id | uuid | FK → organizations ON DELETE CASCADE |
| plan_id | text | FK → plans |
| provider | text | NOT NULL |
| provider_session_id | text | UQ |
| status | text | CK `IN ('Open','Completed','Expired')` |
| created_by_membership_id | uuid | FK composta |
| created_at / expires_at | timestamptz | NOT NULL |

#### `billing.webhook_events` (sem RLS; acesso só por `nexora_system`)
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK |
| provider | text | NOT NULL |
| provider_event_id | text | NOT NULL |
| event_type | text | NOT NULL |
| organization_id | uuid? | resolvido no processamento |
| payload_sha256 | bytea | NOT NULL (o payload bruto não é guardado; só os campos necessários) |
| status | text | CK `IN ('Received','Processed','Ignored','Failed')` |
| error_code | text? | |
| received_at / processed_at | timestamptz | `processed_at` anulável |

UQ: `(provider, provider_event_id)` (BR-13, idempotência pela constraint).

### 3.6 Schema `infra`

#### `infra.outbox_messages` (sem RLS; app só `INSERT`, system processa)
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK |
| type | text | ex.: `email.invitation` |
| payload | jsonb | NOT NULL; contém os dados para renderizar o e-mail (inclui o link com token **em claro** — ver §6.3) |
| organization_id | uuid? | contexto para logs |
| traceparent | text? | W3C trace context da operação de origem |
| created_at / available_at | timestamptz | NOT NULL |
| attempts | int | NOT NULL default 0 |
| last_error | text? | ≤ 2000, sem dados sensíveis |
| processed_at / dead_lettered_at | timestamptz? | |

IX: `(available_at) WHERE processed_at IS NULL AND dead_lettered_at IS NULL`.

#### `infra.idempotency_keys` (RLS por usuário)
| Coluna | Tipo | Regras |
|---|---|---|
| id | uuid | PK |
| user_id | uuid | FK → `identity.users` ON DELETE CASCADE |
| endpoint | text | método + template de rota |
| key | text | ≤ 128 |
| request_sha256 | bytea | NOT NULL; mesma chave com corpo diferente → `409 idempotency.key_reused` |
| response_status | int | NOT NULL |
| response_body | jsonb? | |
| created_at / expires_at | timestamptz | NOT NULL (24 h) |

UQ: `(user_id, endpoint, key)`.

## 4. Roles, RLS e caminhos cross-tenant

### 4.1 Roles do banco

| Role | Uso | Atributos | RLS |
|---|---|---|---|
| `nexora_owner` | Dono dos schemas/objetos; executa migrations (`Nexora.Tools migrate` / `nexora-migrator`) | LOGIN, NOSUPERUSER, **NOBYPASSRLS** | Policy explícita `owner_all` (USING true) em cada tabela com RLS, para migrations de dados |
| `nexora_app` | Conexão de requests HTTP | LOGIN, NOSUPERUSER, **NOBYPASSRLS**, sem ownership | Policies de tenant (abaixo) |
| `nexora_system` | Workers, jobs de retenção, processamento de webhook | LOGIN, NOSUPERUSER, **NOBYPASSRLS** | Policy `system_all` (USING true) somente nas tabelas que os jobs precisam |

Nenhum role usa `BYPASSRLS`. O acesso irrestrito existe **por policy explícita e por role**, o que torna auditável onde ele existe. Todas as tabelas com RLS usam `ENABLE` **e** `FORCE ROW LEVEL SECURITY`, para que nem o dono escape das policies.

Os roles são objetos do cluster: criados por `infra/postgres/init/01-roles.sh` (Compose e Testcontainers, com senhas vindas de variáveis). `GRANT`s, policies e funções ficam em **migrations** (NFR-MIG-04).

A conexão `System` só pode ser obtida via `ISystemDbConnectionFactory`, e o teste de arquitetura restringe quem pode depender dela: workers, `WebhookProcessor` e jobs.

### 4.2 Contexto de sessão (GUCs)

```sql
-- infra/migration: funções auxiliares (STABLE, sem SECURITY DEFINER)
CREATE FUNCTION infra.current_org_id() RETURNS uuid LANGUAGE sql STABLE AS
$$ SELECT NULLIF(current_setting('app.org_id', true), '')::uuid $$;
CREATE FUNCTION infra.current_user_id() RETURNS uuid LANGUAGE sql STABLE AS
$$ SELECT NULLIF(current_setting('app.user_id', true), '')::uuid $$;
```

O UoW executa, **dentro da transação**, `SELECT set_config('app.user_id', $1, true)` e, após a resolução do tenant, `set_config('app.org_id', $2, true)`. O terceiro argumento `true` torna o valor local à transação: ao fazer `COMMIT`/`ROLLBACK` ele desaparece, e a conexão volta limpa ao pool (mitiga R-02). Sem GUC, `current_org_id()` é `NULL` e toda policy de tenant retorna falso (**falha fechada**).

### 4.3 Policies por tabela (esboço)

```sql
-- padrão para tabelas de tenant puro (teams.teams, teams.team_members, billing.subscriptions, billing.checkout_sessions)
ALTER TABLE teams.teams ENABLE ROW LEVEL SECURITY;
ALTER TABLE teams.teams FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON teams.teams TO nexora_app
  USING (organization_id = infra.current_org_id())
  WITH CHECK (organization_id = infra.current_org_id());
CREATE POLICY system_all ON teams.teams TO nexora_system USING (true) WITH CHECK (true);
CREATE POLICY owner_all  ON teams.teams TO nexora_owner  USING (true) WITH CHECK (true);

-- orgs.memberships: leitura também das próprias memberships (listar "minhas orgs", resolver tenant)
CREATE POLICY tenant_rw ON orgs.memberships TO nexora_app
  USING (organization_id = infra.current_org_id())
  WITH CHECK (organization_id = infra.current_org_id());
CREATE POLICY self_read ON orgs.memberships FOR SELECT TO nexora_app
  USING (user_id = infra.current_user_id());

-- orgs.organizations: a org do contexto, ou orgs em que o usuário tem membership não removido
CREATE POLICY tenant_rw ON orgs.organizations TO nexora_app
  USING (id = infra.current_org_id())
  WITH CHECK (id = infra.current_org_id());          -- criação: app define app.org_id = novo id antes do INSERT
CREATE POLICY member_read ON orgs.organizations FOR SELECT TO nexora_app
  USING (EXISTS (SELECT 1 FROM orgs.memberships m
                 WHERE m.organization_id = organizations.id
                   AND m.user_id = infra.current_user_id()
                   AND m.status <> 'Removed'));       -- subconsulta sujeita a self_read; sem recursão

-- orgs.invitations: só no contexto da org (o aceite estabelece o contexto via resolve_invitation)
CREATE POLICY tenant_rw ON orgs.invitations TO nexora_app
  USING (organization_id = infra.current_org_id())
  WITH CHECK (organization_id = infra.current_org_id());

-- audit.audit_events: eventos da org do contexto, ou eventos de escopo usuário do próprio usuário
CREATE POLICY read_events ON audit.audit_events FOR SELECT TO nexora_app
  USING (organization_id = infra.current_org_id()
         OR (scope = 'user' AND subject_user_id = infra.current_user_id()));
CREATE POLICY insert_events ON audit.audit_events FOR INSERT TO nexora_app
  WITH CHECK ((scope = 'organization' AND organization_id = infra.current_org_id())
           OR (scope = 'user' AND organization_id IS NULL AND subject_user_id = infra.current_user_id()));

-- infra.idempotency_keys: por usuário
CREATE POLICY own_keys ON infra.idempotency_keys TO nexora_app
  USING (user_id = infra.current_user_id()) WITH CHECK (user_id = infra.current_user_id());
```

Nos fluxos de identidade (signup, login, refresh, reset), o handler define `app.user_id` = id do usuário-sujeito antes de gravar auditoria de escopo `user`. Login com e-mail inexistente não gera evento.

### 4.4 Caminhos cross-tenant (explícitos e enumerados)

| Caminho | Mecanismo | Por que é seguro |
|---|---|---|
| Listar minhas orgs (`/me`, login) | Policies `self_read` + `member_read` com `app.user_id` | Só retorna memberships do próprio usuário autenticado |
| Resolver tenant de um request | `self_read` (membership do próprio usuário na org da rota) | O `orgId` da rota só filtra; a linha precisa ter `user_id = sub` |
| Criar organização | App define `app.org_id = novo id` na transação antes dos `INSERT`s (org, membership Owner, subscription Free) | `WITH CHECK` garante que tudo é gravado só com aquele id |
| Aceitar/recusar convite por token | `orgs.resolve_invitation(token_hash bytea) RETURNS TABLE(invitation_id uuid, organization_id uuid)` **SECURITY DEFINER**, owner `nexora_owner`, `SET search_path = pg_catalog, orgs`, `EXECUTE` só para `nexora_app`; depois a app define `app.org_id` | Exige o hash de um token de 256 bits (capacidade); devolve só identificadores |
| Ver meus convites pendentes (por e-mail verificado) | `orgs.pending_invitations_for(email_normalized text)` SECURITY DEFINER, retorna `(invitation_id, organization_id, org_name, role, expires_at)` | A app só passa o e-mail **verificado** do usuário autenticado; teste de arquitetura impede outra origem do argumento |
| Workers, retenção, expurgo de org, outbox | Conexão `nexora_system` + policies `system_all` | Uso restrito por teste de arquitetura; cada job registra auditoria `actor_type=system` |
| Webhooks de pagamento | `nexora_system` após validar a assinatura; `organization_id` resolvido pelo `provider_subscription_id`/metadados | Só processa após HMAC válido; idempotente por constraint |

## 5. Estratégia de migrations

- **Ferramenta:** EF Core Migrations no projeto `Nexora.Migrations`, com um `MigrationsDbContext` que aplica as configurações (`IEntityTypeConfiguration`) de **todos** os módulos. Resultado: um único histórico (`infra.__ef_migrations_history`), FKs cross-schema e ordenação trivial. Os DbContexts de runtime de cada módulo não têm migrations.
- **SQL bruto em migrations** (`migrationBuilder.Sql`) para: funções `infra.current_*`, policies RLS, `FORCE ROW LEVEL SECURITY`, funções SECURITY DEFINER, `GRANT`s por role, índices parciais/expressões que o EF não modela bem, e dados de produto (`billing.plans`).
- **Execução:**
  - dev: `dotnet run --project backend/src/Nexora.Tools -- migrate` (conexão `Migrations`/`nexora_owner`);
  - Compose `full`: serviço `nexora-migrator` com **bundle** (`dotnet ef migrations bundle --self-contained`), executado antes da API;
  - testes: o fixture aplica as migrations como `nexora_owner` num container novo por execução de suíte, e os testes rodam como `nexora_app`.
- **Nunca** `Database.Migrate()` no startup da API (NFR-MIG-01).
- **Compatibilidade:** mudanças incompatíveis seguem expand → migrate → contract em migrations separadas (NFR-MIG-03). Migrations são imutáveis depois de mescladas em `main`.
- **Verificação no CI (NFR-MIG-02):** (1) aplicar todas as migrations do zero no PostgreSQL 18; (2) `dotnet ef migrations has-pending-model-changes` deve falhar se o modelo divergir; (3) testes de RLS: toda tabela de `orgs`, `teams`, `billing.subscriptions`, `billing.checkout_sessions`, `audit` e `infra.idempotency_keys` tem RLS habilitado e forçado (consulta a `pg_class.relrowsecurity/relforcerowsecurity`); `nexora_app` não tem `BYPASSRLS` nem ownership; (4) teste que tenta ler/escrever dados de outra org **com o query filter da aplicação desligado** (NFR-SEC-01).

## 6. Seed e dados de demonstração

### 6.1 Seed de desenvolvimento (idempotente)
`Nexora.Tools seed` (só `Development`): faz upsert por chaves naturais e pode rodar várias vezes (NFR-MIG-05).
- Usuários verificados com senha conhecida documentada no README (`owner@nexora.local`, `admin@…`, `manager@…`, `member@…`, `outsider@…`).
- Orgs `acme` (Free) e `globex` (Paid), com memberships em papéis variados; `outsider` pertence só a `globex` (base de testes manuais de isolamento).
- Equipes, um convite `Pending`, um `Expired` e um `Canceled`.
- Os eventos de auditoria correspondentes são gerados pelos **mesmos handlers** da aplicação (o seed chama a camada de aplicação, não faz `INSERT` direto), o que garante coerência.

### 6.2 Dados de demonstração / performance
`Nexora.Tools demo --scale small|perf`:
- `small`: 3 orgs, ~30 usuários, 6 equipes, ~500 eventos de auditoria, para demonstrações.
- `perf`: dataset de NFR-PERF-01: 1 org com **10.000 membros**, 200 equipes, 2.000 convites e **1.000.000** de eventos de auditoria com distribuição realista de ações/atores ao longo de 365 dias. Inserção em lote via `COPY` binário (Npgsql) **como `nexora_owner`**, aceitável por ser ferramenta de dev, explícita e fora do runtime. Usado pelo teste de carga k6 sob demanda.

### 6.3 Nota de segurança sobre a outbox
O link com token em claro existe só no `payload` da mensagem de e-mail até o envio. Após `processed_at`, o worker substitui o payload por uma versão sem o link. Mensagens em dead-letter são expurgadas em 7 dias. Isso mantém NFR-SEC-06 (tokens persistidos só como hash) com uma exceção documentada e de vida curta.

## 7. Testes do modelo de dados

| Caso | Tipo | Cobre |
|---|---|---|
| Migrations do zero + sem mudanças pendentes | Integração (CI) | NFR-MIG-02 |
| Todas as tabelas de tenant com RLS ENABLE+FORCE; roles sem BYPASSRLS | Integração | NFR-MIG-04, NFR-SEC-01 |
| Leitura/escrita cross-org negada por RLS com query filter desligado | Integração | NFR-SEC-01 |
| Conexão sem GUC retorna zero linhas | Integração | falha fechada |
| GUC não vaza entre requests (pool, 200 requests alternando orgs em paralelo) | Integração (concorrência) | R-02 |
| FK composta impede `team_members` com membership de outra org | Integração | integridade cross-tenant |
| UQ parciais (membership ativo único, convite pendente único, um refresh vivo por família) | Integração | BR-06, AUTH-006 |
| `resolve_invitation` não devolve nada para hash desconhecido e só retorna ids | Integração | §4.4 |
| Seed idempotente (rodar 2×, contagens iguais) | Integração | NFR-MIG-05 |
| Índices começando por `organization_id` em tabelas de tenant (consulta ao catálogo) | Integração | NFR-PERF-04 |
