# 08 — Membros, convites e equipes: visão geral

| Campo | Valor |
|---|---|
| Status | Em revisão |
| Última revisão | 2026-12-15 |
| Dependências da área | 07-tenancy (isolamento), 09-authorization (permissões), 11-plans-and-billing (limites), 10-audit |

## 1. Specs desta área

| ID | Spec | Release | Milestone |
|---|---|---|---|
| [MEM-001](MEM-001-invitations.md) | Convites: criar, reenviar, cancelar, listar | R1 | M4 |
| [MEM-002](MEM-002-accept-invitation.md) | Aceitar ou recusar convite | R1 | M4 |
| [MEM-003](MEM-003-manage-members.md) | Gerir membros: papel, suspensão, reativação, remoção | R1 | M4 |
| [MEM-004](MEM-004-owner-invariant-and-transfer.md) | Invariante do último Owner e transferência de propriedade | R1 | M4 |
| [MEM-005](MEM-005-leave-organization.md) | Sair da organização | R1 | M4 |
| [TEAM-001](TEAM-001-teams.md) | Equipes | R1 | M6 |
| [TEAM-002](TEAM-002-team-members.md) | Membros e líderes de equipe | R1 | M6 |

## 2. Hierarquia de papéis (referência)

| Papel | Nível | Observação |
|---|:-:|---|
| Owner | 40 | Responsável pela org e pelo plano |
| Admin | 30 | Administra membros e equipes |
| Manager | 20 | Gere equipes que lidera |
| Member | 10 | Participante |

Regras de hierarquia: BR-02 e BR-03. Matriz completa em AUTHZ-001.

## 3. Endpoints da área

| Método | Rota | Spec | Permissão |
|---|---|---|---|
| GET | `/api/v1/orgs/{orgId}/invitations` | MEM-001 | `invitations.read` |
| POST | `/api/v1/orgs/{orgId}/invitations` | MEM-001 | `members.invite` |
| POST | `/api/v1/orgs/{orgId}/invitations/{invitationId}/resend` | MEM-001 | `members.invite` |
| DELETE | `/api/v1/orgs/{orgId}/invitations/{invitationId}` | MEM-001 | `members.invite` |
| POST | `/api/v1/invitations/preview` | MEM-002 | Anônimo (token) |
| POST | `/api/v1/invitations/accept` | MEM-002 | Autenticado (token) |
| POST | `/api/v1/invitations/decline` | MEM-002 | Anônimo (token) |
| GET | `/api/v1/me/invitations` | MEM-002 | Autenticado (e-mail verificado) |
| POST | `/api/v1/me/invitations/{invitationId}/accept` | MEM-002 | Autenticado (e-mail verificado) |
| POST | `/api/v1/me/invitations/{invitationId}/decline` | MEM-002 | Autenticado (e-mail verificado) |
| GET | `/api/v1/orgs/{orgId}/members` | MEM-003 | `members.read` |
| GET | `/api/v1/orgs/{orgId}/members/{membershipId}` | MEM-003 | `members.read` |
| PATCH | `/api/v1/orgs/{orgId}/members/{membershipId}` | MEM-003, MEM-004 | `members.manage` (+ `members.manage_owners` para Owner) |
| POST | `/api/v1/orgs/{orgId}/members/{membershipId}/suspend` | MEM-003 | `members.manage` |
| POST | `/api/v1/orgs/{orgId}/members/{membershipId}/reactivate` | MEM-003 | `members.manage` |
| DELETE | `/api/v1/orgs/{orgId}/members/{membershipId}` | MEM-003 | `members.manage` |
| POST | `/api/v1/orgs/{orgId}/ownership-transfer` | MEM-004 | `members.manage_owners` |
| POST | `/api/v1/orgs/{orgId}/members/me/leave` | MEM-005 | Membership próprio (inclusive suspenso) |
| GET | `/api/v1/orgs/{orgId}/teams` | TEAM-001 | `teams.read` |
| POST | `/api/v1/orgs/{orgId}/teams` | TEAM-001 | `teams.manage` |
| GET | `/api/v1/orgs/{orgId}/teams/{teamId}` | TEAM-001 | `teams.read` |
| PATCH | `/api/v1/orgs/{orgId}/teams/{teamId}` | TEAM-001 | `teams.manage` |
| DELETE | `/api/v1/orgs/{orgId}/teams/{teamId}` | TEAM-001 | `teams.manage` |
| GET | `/api/v1/orgs/{orgId}/teams/{teamId}/members` | TEAM-002 | `teams.read` |
| POST | `/api/v1/orgs/{orgId}/teams/{teamId}/members` | TEAM-002 | `teams.manage_members` (escopo) |
| PATCH | `/api/v1/orgs/{orgId}/teams/{teamId}/members/{membershipId}` | TEAM-002 | `teams.manage` (definir líder) |
| DELETE | `/api/v1/orgs/{orgId}/teams/{teamId}/members/{membershipId}` | TEAM-002 | `teams.manage_members` (escopo) |

## 4. Códigos de erro da área

| Código | HTTP | Significado |
|---|---|---|
| `plan.limit_reached` | 409 | Limite do plano atingido (`limit`, `current`, `resource` no corpo) |
| `invitation.already_member` | 409 | E-mail já tem membership `Active`/`Suspended` na org |
| `invitation.already_pending` | 409 | Já existe convite pendente para o e-mail (a UI oferece reenviar) |
| `invitation.not_pending` | 409 | Operação exige convite `Pending` |
| `invitation.resend_too_soon` | 409 | Reenvio antes de 60 s do último envio |
| `invitation.resend_limit` | 409 | Máximo de 5 reenvios atingido |
| `invitation.invalid` | 400 | Token desconhecido/malformado |
| `invitation.expired` | 410 | Convite expirado |
| `invitation.canceled` | 410 | Convite cancelado |
| `invitation.already_used` | 410 | Convite já aceito |
| `invitation.declined` | 410 | Convite recusado |
| `invitation.organization_unavailable` | 410 | Org pendente de exclusão ou excluída |
| `invitation.email_mismatch` | 403 | Usuário autenticado com e-mail diferente do convidado |
| `authz.insufficient_rank` | 403 | Ator tenta atribuir papel ou agir sobre membro acima do permitido (BR-03) |
| `org.last_owner` | 409 | Operação deixaria a org sem Owner ativo (BR-01) |
| `member.cannot_target_self` | 409 | Ação administrativa sobre si mesmo (use `leave`) |
| `member.not_active` | 409 | Operação exige membership `Active` |
| `member.not_suspended` | 409 | Reativar membership que não está suspenso |
| `team.name_taken` | 409 | Nome de equipe já usado na org |
| `team.already_member` | 409 | Membership já está na equipe |
| `team.member_not_active` | 409 | Só memberships `Active` podem ser adicionados a equipes |
| `team.lead_requires_manager` | 409 | Líder precisa ter papel Manager ou superior |
| `concurrency.conflict` | 409 | Versão divergente |

## 5. Modelo de dados da área (visão)

```mermaid
erDiagram
    ORGANIZATIONS ||--o{ MEMBERSHIPS : tem
    ORGANIZATIONS ||--o{ INVITATIONS : emite
    ORGANIZATIONS ||--o{ TEAMS : tem
    TEAMS ||--o{ TEAM_MEMBERS : contém
    MEMBERSHIPS ||--o{ TEAM_MEMBERS : participa
    INVITATIONS |o--o| MEMBERSHIPS : "origina"
    INVITATIONS {
        uuid id PK
        uuid organization_id FK
        text email "como digitado"
        text email_normalized
        text role
        text status "Pending|Accepted|Declined|Canceled|Expired"
        bytea token_hash UK
        timestamptz expires_at
        uuid invited_by_membership_id
        int resend_count
        timestamptz last_sent_at
        uuid accepted_by_user_id
        timestamptz accepted_at
        timestamptz finalized_at
        text cancel_reason "manual|org_deletion"
        timestamptz created_at
    }
    TEAMS {
        uuid id PK
        uuid organization_id FK
        text name
        text name_normalized
        text description
        uuid created_by_membership_id
        timestamptz created_at
        timestamptz updated_at
        timestamptz deleted_at
    }
    TEAM_MEMBERS {
        uuid organization_id PK
        uuid team_id PK
        uuid membership_id PK
        bool is_lead
        uuid added_by_membership_id
        timestamptz added_at
    }
```

Índices e constraints: `invitations` único parcial `(organization_id, email_normalized) WHERE status = 'Pending'`; `teams` único parcial `(organization_id, name_normalized) WHERE deleted_at IS NULL`; FKs compostas `(organization_id, team_id)` e `(organization_id, membership_id)` (TEN-002.FR-11). `memberships`: ver `07-tenancy/README.md`.

## 6. Contagem para limites de plano (BR-07)

| Recurso | Conta | Lock |
|---|---|---|
| Membros | memberships `Active` + `Suspended` + convites `Pending` não expirados | `SELECT … FOR UPDATE` na linha de `organizations` |
| Equipes | equipes com `deleted_at IS NULL` | idem |

O lock na linha da org serializa operações que alteram contagens ou o conjunto de Owners da mesma org (também usado em MEM-004), sem bloquear outras orgs.

## 7. Premissas da área

| ID | Premissa |
|---|---|
| MEM-P-01 | E-mail dos membros é visível apenas para quem tem `members.read_email` (Owner, Admin). Manager e Member veem nome, papel e equipes (minimização). |
| MEM-P-02 | Convite pode ser para qualquer papel até o nível do ator (BR-03); convite com papel Owner só por Owner. |
| MEM-P-03 | Aceitar um convite não reverifica o limite do plano: o convite pendente já era contado (BR-07). |
| MEM-P-04 | Membro suspenso pode sair da org (exceção no `TenantResolutionFilter`), por respeito à autonomia do titular. |
| MEM-P-05 | Equipes são excluídas logicamente (`deleted_at`), mantendo histórico; nome volta a ficar disponível. |
| MEM-P-06 | Somente Admin+ edita nome/descrição de equipe e define líderes; Manager líder gere a composição (membros não líderes) da própria equipe. |
