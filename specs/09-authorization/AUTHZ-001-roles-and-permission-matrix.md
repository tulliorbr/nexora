# AUTHZ-001 — Papéis, permissões e matriz por endpoint

| Campo | Valor |
|---|---|
| ID | AUTHZ-001 |
| Status | Em revisão |
| Release / Milestone | R1 / M5 |
| Dependências | TEN-*, MEM-*, TEAM-*, AUD-*, BIL-*, PRIV-* |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Definir de forma clara e verificável o que cada papel pode fazer, e qual permissão cada endpoint exige.

## 2. Contexto e escopo
- **Dentro:** papéis fixos e níveis, catálogo fechado de permissões, mapa papel → permissões, matriz endpoint → classe/permissão/regra contextual.
- **Fora:** mecanismo de aplicação (AUTHZ-002), UI (AUTHZ-003), permissões customizadas (futuro).

## 3. Atores e pré-condições
Owner, Admin, Manager, Member (membership `Active`).

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUTHZ-001.FR-01 | Papéis fixos com níveis: Owner 40, Admin 30, Manager 20, Member 10. | MUST |
| AUTHZ-001.FR-02 | Catálogo fechado de permissões (§5.1), definido como enum/constantes em código. | MUST |
| AUTHZ-001.FR-03 | Mapa papel → permissões (§5.2) como única fonte de verdade em código; Owner tem todas. | MUST |
| AUTHZ-001.FR-04 | Todo endpoint aparece na matriz (§5.3) com classe, permissão e regra contextual; a tabela de testes de AUTHZ-002 é derivada desta matriz. | MUST |
| AUTHZ-001.FR-05 | A lista efetiva de permissões do usuário na org é retornada em `GET /orgs/{orgId}` (TEN-003.FR-02). | MUST |

## 5. Regras de negócio

### 5.1 Catálogo de permissões

| Permissão | Descrição |
|---|---|
| `org.read` | Ver dados e configurações da org |
| `org.update` | Editar nome, slug, fuso |
| `org.delete` | Solicitar/cancelar exclusão da org |
| `members.read` | Listar/ver membros (nome, papel, status, equipes) |
| `members.read_email` | Ver e-mails dos membros (MEM-P-01) |
| `members.invite` | Criar, reenviar e cancelar convites |
| `invitations.read` | Listar convites da org |
| `members.manage` | Mudar papel (até Admin), suspender, reativar, remover membros de nível inferior |
| `members.manage_owners` | Conceder/retirar Owner, transferir propriedade, agir sobre Owners |
| `teams.read` | Ver equipes e composição |
| `teams.manage` | Criar/editar/excluir equipes, definir líderes, gerir composição de qualquer equipe |
| `teams.manage_members` | Gerir composição (membros não líderes); para Manager, só nas equipes que lidera |
| `audit.read` | Consultar a auditoria da org |
| `billing.read` | Ver plano, uso e assinatura |
| `billing.manage` | Checkout, portal, cancelar/retomar assinatura |

### 5.2 Mapa papel → permissões

| Permissão | Owner | Admin | Manager | Member |
|---|:-:|:-:|:-:|:-:|
| `org.read` | ✅ | ✅ | ✅ | ✅ |
| `org.update` | ✅ | ✅ | — | — |
| `org.delete` | ✅ | — | — | — |
| `members.read` | ✅ | ✅ | ✅ | ✅ |
| `members.read_email` | ✅ | ✅ | — | — |
| `members.invite` | ✅ | ✅ | — | — |
| `invitations.read` | ✅ | ✅ | — | — |
| `members.manage` | ✅ | ✅ | — | — |
| `members.manage_owners` | ✅ | — | — | — |
| `teams.read` | ✅ | ✅ | ✅ | ✅ |
| `teams.manage` | ✅ | ✅ | — | — |
| `teams.manage_members` | ✅ | ✅ | ✅ (escopo de líder) | — |
| `audit.read` | ✅ | ✅ | — | — |
| `billing.read` | ✅ | ✅ | — | — |
| `billing.manage` | ✅ | — | — | — |

### 5.3 Matriz endpoint → autorização

Legenda de classe: **A** anônimo · **U** usuário (próprio) · **T** tenant. "Contexto" = regra resource-based aplicada no handler.

**Autenticação e conta (06-authentication, 16-privacy-lgpd, 10-audit)**

| Endpoint | Classe | Permissão / regra |
|---|:-:|---|
| `GET /auth/csrf`, `POST /auth/signup`, `/auth/email/verify`, `/auth/email/resend`, `/auth/login`, `/auth/password/forgot`, `/auth/password/reset` | A | Justificativa: pré-autenticação; rate limit (AUTH-007) |
| `GET /auth/external/google/start`, `/callback` | A | Fluxo OIDC (AUTH-005) |
| `POST /auth/refresh`, `POST /auth/logout` | A* | Autenticados pelo refresh cookie/sessão (AUTH-006) |
| `GET /auth/me`, `POST /auth/password/change`, `DELETE /auth/external/google`, `POST /auth/reauthenticate` | U | Próprio usuário |
| `GET /auth/sessions`, `DELETE /auth/sessions/{id}`, `POST /auth/sessions/revoke-others` | U | Próprio usuário; sessão alheia → 404 |
| `GET /me/security-events` | U | Próprio usuário (AUD-002) |
| `POST /me/data-export`, `GET /me/deletion-check`, `DELETE /me` | U | Próprio usuário + reautenticação recente quando exigida (PRIV-002/003) |

**Tenancy (07)**

| Endpoint | Classe | Permissão / regra |
|---|:-:|---|
| `GET /orgs` | U | Próprias memberships |
| `POST /orgs`, `GET /orgs/slug-availability` | U | Limite de criação (TEN-001.BR-03) |
| `PUT /me/active-organization` | U | Membership `Active` na org informada |
| `GET /orgs/{orgId}` | T | `org.read` |
| `PATCH /orgs/{orgId}` | T | `org.update` |
| `POST /orgs/{orgId}/deletion`, `DELETE /orgs/{orgId}/deletion` | T | `org.delete` (+ reautenticação no POST) |

**Membros e convites (08)**

| Endpoint | Classe | Permissão / regra |
|---|:-:|---|
| `GET /orgs/{orgId}/invitations` | T | `invitations.read` |
| `POST /orgs/{orgId}/invitations` | T | `members.invite` · contexto: papel convidado ≤ papel do ator; Owner só por Owner |
| `POST …/invitations/{id}/resend`, `DELETE …/invitations/{id}` | T | `members.invite` |
| `POST /invitations/preview`, `POST /invitations/decline` | A | Token do convite (MEM-002) |
| `POST /invitations/accept` | U | Token + e-mail verificado igual ao convidado |
| `GET /me/invitations`, `POST /me/invitations/{id}/accept`, `/decline` | U | E-mail verificado igual ao convidado |
| `GET /orgs/{orgId}/members`, `GET …/members/{id}` | T | `members.read`; campo `email` só com `members.read_email` |
| `PATCH …/members/{id}` | T | `members.manage` · contexto: alvo de nível inferior e papel ≤ ator; envolver Owner exige `members.manage_owners` |
| `POST …/members/{id}/suspend`, `/reactivate`, `DELETE …/members/{id}` | T | `members.manage` · contexto: alvo de nível inferior (Owner→Owner com `members.manage_owners`); não pode ser o próprio ator |
| `POST /orgs/{orgId}/ownership-transfer` | T | `members.manage_owners` |
| `POST /orgs/{orgId}/members/me/leave` | T* | Membership próprio (`Active` ou `Suspended`) — sem permissão adicional |

**Equipes (08)**

| Endpoint | Classe | Permissão / regra |
|---|:-:|---|
| `GET /orgs/{orgId}/teams`, `GET …/teams/{id}`, `GET …/teams/{id}/members` | T | `teams.read` |
| `POST /orgs/{orgId}/teams`, `PATCH …/teams/{id}`, `DELETE …/teams/{id}` | T | `teams.manage` |
| `POST …/teams/{id}/members`, `DELETE …/teams/{id}/members/{membershipId}` | T | `teams.manage` **ou** `teams.manage_members` com contexto: ator é líder da equipe e o alvo não é líder; `isLead=true` no POST exige `teams.manage` |
| `PATCH …/teams/{id}/members/{membershipId}` (liderança) | T | `teams.manage` |

**Auditoria (10)**

| Endpoint | Classe | Permissão / regra |
|---|:-:|---|
| `GET /orgs/{orgId}/audit-events`, `GET …/audit-events/{id}` | T | `audit.read` |
| `GET /audit-actions` | U | Catálogo estático de ações (sem dados de tenant) |

**Planos e billing (11)**

| Endpoint | Classe | Permissão / regra |
|---|:-:|---|
| `GET /plans` | U | Catálogo de planos |
| `GET /orgs/{orgId}/plan` | T | `org.read` para limites/uso resumidos; detalhes de assinatura exigem `billing.read` |
| `POST /orgs/{orgId}/billing/checkout`, `/portal`, `/cancel`, `/resume` | T | `billing.manage` |
| `POST /billing/webhooks/{provider}` | A | Assinatura do provedor (BIL-003); sem cookie/CSRF |
| `POST /dev/billing/simulate` | T* | Só em Development/Test (endpoint inexistente em outros ambientes) + `billing.manage` na org alvo |

`A*`/`T*`: exceções documentadas (autenticação por cookie de refresh; rota de saída liberada para suspensos; endpoint só de dev).

## 6. NFR relevantes
NFR-SEC-02, NFR-MNT-05.

## 7. Fluxos
Não se aplica (spec de referência). Exemplos de uso em AUTHZ-002 §7.

## 8. Cenários de erro e limites
Ver `09-authorization/README.md` §3.

## 9. Critérios de aceite
- **AUTHZ-001.AC-01** — O mapa papel → permissões em código é idêntico à tabela §5.2 (teste que compara com uma fixture gerada a partir desta tabela).
- **AUTHZ-001.AC-02** — Todo endpoint registrado na aplicação está presente na fixture da matriz §5.3 com classe e permissão; endpoint ausente faz o teste falhar (AUTHZ-002.AC-01).
- **AUTHZ-001.AC-03** — Para cada endpoint T e cada papel (Owner, Admin, Manager, Member), a resposta é autorizada ou `403 authz.forbidden` conforme §5.2 (teste data-driven com 4 papéis × N endpoints).
- **AUTHZ-001.AC-04** — `GET /orgs/{orgId}` retorna exatamente a lista de permissões do papel do usuário.
- **AUTHZ-001.AC-05** — Owner possui todas as permissões do catálogo (teste de propriedade: nova permissão adicionada ao enum sem entrar no mapa do Owner falha).

## 10. Contratos
Lista de permissões como strings estáveis (§5.1) em `GET /orgs/{orgId}.permissions`.

## 11. Impacto no modelo de dados
Nenhum (papel em `memberships.role`; permissões derivadas em código).

## 12. Autorização e segurança
Mudança nesta matriz é mudança de segurança: exige atualização da spec, da fixture e revisão explícita (checklist de PR, NFR-MNT-05).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Fixture da matriz × código | Unit | AC-01, AC-05 |
| Enumeração de endpoints × fixture | Integração | AC-02 |
| Matriz papel × endpoint | Integração API data-driven | AC-03 |
| Permissões no contexto da org | Integração API | AC-04 |

## 14. Dependências e riscos
As rotas de AUD, BIL e PRIV seguem os nomes das respectivas specs (lote 3); divergências devem ser corrigidas aqui, pois esta matriz é a fonte de autorização.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
