# 07 — Tenancy: visão geral e modelo de isolamento

| Campo | Valor |
|---|---|
| Status | Em revisão |
| Última revisão | 2026-12-15 |
| ADRs relacionados (Fase C) | ADR-003 (multi-tenancy), ADR-004 (autorização) |
| Decisões | D-002 (RLS no R1), D-004 (mesma origem) |

## 1. Specs desta área

| ID | Spec | Release | Milestone |
|---|---|---|---|
| [TEN-001](TEN-001-create-organization.md) | Criar organização (onboarding) | R1 | M3 |
| [TEN-002](TEN-002-tenant-resolution-and-isolation.md) | Resolução de tenant e isolamento (app + RLS) | R1 | M3 |
| [TEN-003](TEN-003-switch-active-organization.md) | Listar e trocar organização ativa | R1 | M3 |
| [TEN-004](TEN-004-organization-settings.md) | Configurações da organização | R1 | M3 |
| [TEN-005](TEN-005-organization-deletion.md) | Exclusão de organização com carência | R1 | M4 |

## 2. Modelo de isolamento (normativo)

**Banco compartilhado, schema compartilhado, coluna `organization_id`**, com duas camadas independentes. Um vazamento exige falha simultânea nas duas.

### 2.1 Camada 1 — aplicação
1. Toda rota de dados de tenant tem a forma `/api/v1/orgs/{orgId}/...`. O `orgId` da rota é **seletor**, nunca prova (BR-11).
2. Um filtro de endpoint (`TenantResolutionFilter`) executa, antes do handler:
   - lê `orgId` da rota (UUID inválido → 404);
   - consulta o **membership** do usuário autenticado (`sub`) nessa org, **sem cache** (consulta indexada por `(organization_id, user_id)`);
   - preenche o `ITenantContext` (`OrganizationId`, `MembershipId`, `Role`, `OrganizationStatus`) — imutável durante o request.
3. Entidades `ITenantScoped` têm **global query filter** do EF Core: `e.OrganizationId == tenantContext.OrganizationId`.
4. Ao gravar, um `SaveChangesInterceptor` preenche `organization_id` a partir do `ITenantContext` e **rejeita** (exceção, 500 + log de segurança) qualquer entidade tenant-scoped cujo `organization_id` diferente do contexto esteja sendo inserida/alterada.
5. `IgnoreQueryFilters()` é proibido fora de um conjunto explícito de classes (`*CrossTenantQueries`), verificado por teste de arquitetura.
6. DTOs de request **não têm** `organizationId`; campos extras no JSON são ignorados; nenhum parâmetro de query/header define o tenant.

### 2.2 Camada 2 — PostgreSQL Row-Level Security (D-002)

**Roles de banco:**

| Role | Uso | Atributos |
|---|---|---|
| `nexora_owner` | Dono dos schemas e tabelas; usado **só** pelas migrations | `NOLOGIN` em runtime da API; senha só no pipeline de migration |
| `nexora_app` | Conexão da API em requests de usuário | `LOGIN`, **sem** `BYPASSRLS`, sem ownership; `GRANT` mínimo (DML nas tabelas, sem DDL) |
| `nexora_system` | Jobs de background (retenção, expurgo, materialização de expirados, outbox) e processamento de webhooks | `LOGIN`, **`NOBYPASSRLS`**; acesso amplo apenas por policies explícitas `system_all` nas tabelas de que os jobs precisam (ADR-003); usado apenas por um `SystemDbContext` registrado separadamente, nunca injetado em handlers de request |

**Contexto por transação:** toda request em rota de tenant (e toda request autenticada que toque tabelas com RLS) executa dentro de **uma transação explícita** aberta pelo filtro de unit of work. Um `DbTransactionInterceptor` executa no início da transação:

```sql
SELECT set_config('app.user_id', @userId, true),
       set_config('app.org_id',  @orgId,  true);   -- true = local à transação
```

Por ser `is_local = true`, o valor desaparece no `COMMIT`/`ROLLBACK`, eliminando vazamento de contexto entre requests que reutilizam a mesma conexão do pool. Consultas fora de transação veem `app.org_id` vazio e, portanto, **nenhuma linha** (falha fechada).

**Políticas (padrão):**

```sql
ALTER TABLE orgs.memberships ENABLE ROW LEVEL SECURITY;
ALTER TABLE orgs.memberships FORCE ROW LEVEL SECURITY;

CREATE POLICY tenant_isolation ON orgs.memberships
  USING      (organization_id = NULLIF(current_setting('app.org_id', true), '')::uuid)
  WITH CHECK (organization_id = NULLIF(current_setting('app.org_id', true), '')::uuid);

-- leitura das próprias memberships em qualquer org (lista "minhas organizações")
CREATE POLICY own_memberships_read ON orgs.memberships FOR SELECT
  USING (user_id = NULLIF(current_setting('app.user_id', true), '')::uuid);
```

`NULLIF(..., '')` evita erro de cast quando a variável não está definida e faz a política retornar falso.

**Tabelas com RLS no R1:** `orgs.organizations` (por `id`; leitura também para orgs onde o usuário tem membership), `orgs.memberships`, `orgs.invitations`, `teams.teams`, `teams.team_members`, `audit.audit_events` (por org, e por `user_id` para eventos de escopo usuário — detalhe em AUD-001), `billing.subscriptions`. Tabelas de identidade (`identity.*`) são de escopo usuário e **não** têm RLS no R1 (premissa TEN-P-01); são filtradas na aplicação por `user_id`.

### 2.3 Caminhos legitimamente cross-tenant (decisão)

| Caminho | Mecanismo | Justificativa |
|---|---|---|
| Listar minhas organizações (TEN-003) | Política `own_memberships_read` + leitura de `organizations` via membership | Escopo do próprio usuário; não precisa de privilégio extra |
| Pré-visualizar/aceitar/recusar convite por token (MEM-002) | Função `SECURITY DEFINER` `orgs.find_invitation_by_token_hash(bytea)` que retorna apenas colunas mínimas | O token é o único segredo conhecido; a função é estreita, auditável e não abre a tabela inteira |
| Meus convites pendentes por e-mail (MEM-002) | Função `SECURITY DEFINER` `orgs.pending_invitations_for_email(text)` — o e-mail é passado pela aplicação a partir do usuário autenticado verificado | Idem |
| Criar organização (TEN-001) | Transação define `app.org_id` com o id **gerado pela aplicação** antes dos inserts | Mantém o `WITH CHECK` válido sem bypass |
| Webhooks, jobs de retenção/expurgo, materialização de expirados | Role `nexora_system` (sem `BYPASSRLS`; policies `system_all`, ADR-003) via `SystemDbContext` | Operam em lote sobre muitas orgs; cada execução gera log estruturado e métrica; a injeção desse contexto em handlers HTTP de usuário é bloqueada por teste de arquitetura |

**Por que essa combinação e não só uma das opções:** usar apenas `SECURITY DEFINER` obrigaria a escrever funções SQL para todos os jobs (difícil de manter com EF Core); usar apenas um role com bypass para tudo que é cross-tenant ampliaria demais a superfície em caminhos de request de usuário. A regra fica simples: **request de usuário nunca usa bypass**; funções `SECURITY DEFINER` estreitas cobrem os poucos casos de request; jobs usam o role de sistema.

### 2.4 Integridade referencial dentro do tenant
Chaves estrangeiras entre tabelas de tenant são **compostas com `organization_id`** (ex.: `team_members (organization_id, membership_id) → memberships (organization_id, id)`), de modo que o banco impede referenciar um registro de outra org mesmo que a aplicação erre.

## 3. Endpoints da área

| Método | Rota | Spec | Autorização |
|---|---|---|---|
| GET | `/api/v1/orgs` | TEN-003 | Autenticado (escopo usuário) |
| POST | `/api/v1/orgs` | TEN-001 | Autenticado |
| GET | `/api/v1/orgs/slug-availability?slug=` | TEN-001, TEN-004 | Autenticado |
| GET | `/api/v1/orgs/{orgId}` | TEN-003 | `org.read` |
| PATCH | `/api/v1/orgs/{orgId}` | TEN-004 | `org.update` |
| PUT | `/api/v1/me/active-organization` | TEN-003 | Autenticado + membership ativo na org informada |
| POST | `/api/v1/orgs/{orgId}/deletion` | TEN-005 | `org.delete` |
| DELETE | `/api/v1/orgs/{orgId}/deletion` | TEN-005 | `org.delete` |

## 4. Códigos de erro da área

| Código | HTTP | Significado |
|---|---|---|
| `resource.not_found` | 404 | Org inexistente, sem membership, membership `Removed`, ou recurso de outra org |
| `org.membership_suspended` | 403 | Membership `Suspended` nesta org (BR-09) |
| `org.pending_deletion` | 409 | Escrita em org `PendingDeletion` (BR-17) |
| `org.not_pending_deletion` | 409 | Cancelar exclusão de org que não está pendente |
| `org.slug_taken` | 409 | Slug já usado |
| `org.creation_limit_reached` | 409 | Usuário atingiu o máximo de organizações criadas (TEN-001.BR-03) |
| `org.deletion_confirmation_mismatch` | 400 | Confirmação digitada não corresponde ao slug |
| `auth.reauthentication_required` | 403 | Ação sensível exige reautenticação recente (PRIV-002.FR-03) |
| `authz.forbidden` | 403 | Membro sem a permissão exigida (AUTHZ-002) |
| `concurrency.conflict` | 409 | `If-Match`/versão divergente |
| `validation.failed` | 400 | Inclui slug reservado/inválido em `errors.slug` |

## 5. Modelo de dados da área (visão)

```mermaid
erDiagram
    USERS ||--o{ MEMBERSHIPS : participa
    ORGANIZATIONS ||--o{ MEMBERSHIPS : tem
    ORGANIZATIONS {
        uuid id PK
        text name
        text slug UK
        text status "Active|PendingDeletion|Deleted"
        text timezone "IANA"
        uuid created_by_user_id
        timestamptz created_at
        timestamptz updated_at
        timestamptz deletion_requested_at
        uuid deletion_requested_by
        timestamptz purge_scheduled_at
        xid xmin "concorrência otimista"
    }
    MEMBERSHIPS {
        uuid id PK
        uuid organization_id FK
        uuid user_id FK
        text role "Owner|Admin|Manager|Member"
        text status "Active|Suspended|Removed"
        timestamptz joined_at
        timestamptz suspended_at
        uuid suspended_by_membership_id
        timestamptz removed_at
        uuid removed_by_membership_id
        text removal_reason "removed|left|org_deleted|account_deleted"
        uuid invitation_id
    }
```

Índices: único em `organizations.slug`; único parcial `memberships (organization_id, user_id) WHERE status <> 'Removed'`; `memberships (user_id) WHERE status <> 'Removed'`; `memberships (organization_id, role) WHERE status = 'Active'`. `users.last_active_organization_id` (TEN-003). Detalhe final em `05-data-model`.

## 6. Premissas da área

| ID | Premissa |
|---|---|
| TEN-P-01 | Tabelas `identity.*` não têm RLS no R1 (escopo usuário, filtradas na aplicação). Reavaliar se surgir acesso administrativo a usuários. |
| TEN-P-02 | A resolução de membership é feita **sem cache** a cada request de tenant; suspensão e remoção têm efeito imediato (mais estrito que os 30 s de D-010 para sessões). |
| TEN-P-03 | Slug liberado por renomeação fica disponível imediatamente; links antigos com o slug anterior levam ao seletor de organizações. Sem histórico de redirecionamento no R1. |
| TEN-P-04 | Limite anti-abuso: um usuário pode **criar** no máximo 5 organizações não excluídas (configurável). |
| TEN-P-05 | Configurações da org no R1: nome, slug e fuso horário (IANA, padrão `America/Sao_Paulo`). Logo e domínio verificado ficam para depois. |
