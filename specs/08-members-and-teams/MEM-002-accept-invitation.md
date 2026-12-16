# MEM-002 — Aceitar ou recusar convite

| Campo | Valor |
|---|---|
| ID | MEM-002 |
| Status | Em revisão |
| Release / Milestone | R1 / M4 |
| Dependências | MEM-001, AUTH-001, AUTH-002, AUTH-003, TEN-002 (funções `SECURITY DEFINER`), TEN-001 (onboarding) |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que a pessoa convidada entre na organização com poucos passos, tenha ela conta ou não, garantindo que só o dono do e-mail convidado aceite.

## 2. Contexto e escopo
- **Dentro:** pré-visualização do convite pelo link, aceite por token, recusa, lista "meus convites" por e-mail verificado, fluxo de cadastro/login a partir do convite, tratamento de todos os estados finais.
- **Fora:** criação/reenvio/cancelamento (MEM-001).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Convidado sem conta | Recebeu o e-mail com o link |
| Convidado com conta | Autenticado ou capaz de autenticar-se |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| MEM-002.FR-01 | O link leva a `/invitations/accept#token=…`; a SPA remove o token da URL (como AUTH-002.FR-03) e mantém-no **apenas em memória** durante o fluxo da página. | MUST |
| MEM-002.FR-02 | `POST /invitations/preview { token }` (anônimo) retorna, para convite `Pending` válido: nome da org, nome de quem convidou, papel, e-mail convidado **mascarado** (`b***@ex.com`), `expiresAt`. Estados finais retornam o erro correspondente (§8). Usa a função `orgs.find_invitation_by_token_hash`. | MUST |
| MEM-002.FR-03 | Página de convite: se autenticado com o e-mail convidado → botões "Aceitar" e "Recusar"; se autenticado com outro e-mail → aviso de divergência com opção "Sair e entrar com outra conta"; se anônimo → "Entrar" e "Criar conta" (cadastro com e-mail pré-preenchido, AUTH-001 A3) e "Recusar". | MUST |
| MEM-002.FR-04 | `POST /invitations/accept { token }` (autenticado): valida estado `Pending`, não expirado, org `Active`, e BR-04 (e-mail verificado do usuário = `email_normalized` do convite). Em transação com lock da org: cria membership `Active` com o papel do convite e `invitation_id`; convite → `Accepted` (`accepted_by_user_id`, `accepted_at`, `finalized_at`) por atualização condicional (`status='Pending'`); auditoria `invitation.accepted` + `member.joined`; e-mail de aviso para quem convidou. | MUST |
| MEM-002.FR-05 | Usuário com membership `Removed` anterior: cria-se um **novo** membership (histórico preservado). | MUST |
| MEM-002.FR-06 | Após aceitar: `last_active_organization_id` = org e a SPA navega para `/o/{slug}`. | MUST |
| MEM-002.FR-07 | Recusar (`POST /invitations/decline { token }`, anônimo com token, ou pela lista autenticada): convite → `Declined`; auditoria `invitation.declined`; e-mail de aviso para quem convidou. | MUST |
| MEM-002.FR-08 | `GET /me/invitations` lista convites `Pending` válidos destinados ao e-mail verificado do usuário (função `orgs.pending_invitations_for_email`), com org, papel, quem convidou, expira em. | MUST |
| MEM-002.FR-09 | `POST /me/invitations/{id}/accept` e `/decline`: mesmo efeito que FR-04/FR-07, autorizado pela correspondência de e-mail (sem token). Convite de outro e-mail → 404. | MUST |
| MEM-002.FR-10 | Fluxo "convidado sem conta": criar conta → verificar e-mail → login → o destino pós-login mostra os convites pendentes (FR-08) antes do onboarding (TEN-001.FR-07). O token **não** precisa sobreviver a esse fluxo. | MUST |
| MEM-002.FR-11 | Após login, se houver convites pendentes, a SPA mostra um aviso discreto ("Você tem 1 convite") no seletor de organizações. | SHOULD |

## 5. Regras de negócio
BR-04, BR-05, BR-06 (unicidade de membership garantida pelo índice parcial), MEM-P-03 (sem reverificação de limite no aceite).

## 6. NFR relevantes
NFR-SEC-06, NFR-SEC-07, NFR-CON-02, NFR-A11Y-01.

## 7. Fluxos
```mermaid
sequenceDiagram
    actor B as Bruno
    participant S as SPA
    participant A as API
    B->>S: abre /invitations/accept#token=T
    S->>A: POST /invitations/preview {T}
    A-->>S: 200 {org: "Acme", invitedBy: "Ana", role: "Member", email: "b***@ex.com"}
    alt Bruno sem conta
        S->>B: "Criar conta" (e-mail pré-preenchido)
        B->>A: signup → verificação → login
        A-->>S: login 200
        S->>A: GET /me/invitations
        S->>A: POST /me/invitations/{id}/accept
    else Bruno autenticado com bruno@ex.com
        S->>A: POST /invitations/accept {T}
    end
    A-->>S: 200 {organization: {id, slug}, membershipId, role}
    S->>B: navega para /o/acme
```

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Token desconhecido/malformado | 400 | `invitation.invalid` |
| Expirado (inclusive `Pending` vencido não materializado) | 410 | `invitation.expired` |
| Cancelado | 410 | `invitation.canceled` |
| Já aceito | 410 | `invitation.already_used` |
| Recusado | 410 | `invitation.declined` |
| Org `PendingDeletion`/`Deleted` | 410 | `invitation.organization_unavailable` |
| E-mail do usuário diferente | 403 | `invitation.email_mismatch` (corpo traz o e-mail convidado mascarado) |
| Usuário já é membro ativo/suspenso (ex.: aceitou outro convite) | 409 | `invitation.already_member` |
| Aceite sem sessão | 401 | `auth.unauthenticated` |
| Convite de outro e-mail em `/me/invitations/{id}` | 404 | `resource.not_found` |
| Rate limit (`auth-token-ip`) | 429 | `rate_limited` |

Mensagens da SPA para cada 410 explicam o que fazer ("Peça um novo convite a quem convidou você").

## 9. Critérios de aceite
- **MEM-002.AC-01** — Dado convite `Pending` válido e usuário autenticado com o mesmo e-mail (diferença só de maiúsculas), quando aceita, então recebe 200, existe membership `Active` com o papel do convite, o convite fica `Accepted`, há `invitation.accepted` e `member.joined`.
- **MEM-002.AC-02** — Dado convite expirado (relógio +7 d +1 s), então preview e aceite retornam 410 `invitation.expired` e nenhum membership é criado.
- **MEM-002.AC-03** — Dado convite cancelado, então o aceite retorna 410 `invitation.canceled`.
- **MEM-002.AC-04** — Dado convite já aceito, quando o mesmo token é reapresentado (por qualquer usuário), então retorna 410 `invitation.already_used`.
- **MEM-002.AC-05** — Dado convite recusado, então o aceite retorna 410 `invitation.declined`.
- **MEM-002.AC-06** — Dado usuário autenticado com e-mail diferente do convidado, então o aceite retorna 403 `invitation.email_mismatch` e o convite continua `Pending`.
- **MEM-002.AC-07** — Dado token de convite reenviado (token antigo), então retorna 400 `invitation.invalid`.
- **MEM-002.AC-08** — Dadas duas requisições paralelas de aceite do mesmo convite pelo mesmo usuário, então exatamente um membership é criado e a outra resposta é 410 `invitation.already_used`.
- **MEM-002.AC-09** — Dado usuário anteriormente `Removed` da org, quando aceita novo convite, então um novo membership `Active` é criado e o antigo permanece `Removed`.
- **MEM-002.AC-10** — Dado convite para org em `PendingDeletion`, então retorna 410 `invitation.organization_unavailable`.
- **MEM-002.AC-11** — Dado preview anônimo, então a resposta contém o e-mail mascarado e **não** indica se existe conta para o e-mail.
- **MEM-002.AC-12** — Dado usuário com convites para orgs A e B, então `GET /me/invitations` lista os dois; outro usuário não os vê; `POST /me/invitations/{idDeOutro}/accept` retorna 404.
- **MEM-002.AC-13** — Dada recusa anônima por token, então o convite fica `Declined`, há `invitation.declined` e e-mail para quem convidou.
- **MEM-002.AC-14** — E2E (jornada de referência, FLOW-000 §2.1): convite → cadastro com o mesmo e-mail → verificação via Mailpit → login → aceite pela lista → Bruno vê a org Acme.
- **MEM-002.AC-15** — A página de convite não deixa o token na URL e não o grava em `localStorage`/`sessionStorage`.
- **MEM-002.AC-16** — A página de convite cobre todos os estados (válido, cada 410, divergência de e-mail) com mensagens acessíveis e sem violações axe *serious/critical*.

## 10. Contratos
```
POST /api/v1/invitations/preview { "token": "…" }
200 { "organization": { "name": "Acme" }, "invitedBy": { "displayName": "Ana Souza" }, "role": "Member", "emailMasked": "b***@ex.com", "expiresAt": "…" }

POST /api/v1/invitations/accept { "token": "…" }
200 { "organization": { "id", "slug", "name" }, "membershipId": "…", "role": "Member" }

POST /api/v1/invitations/decline { "token": "…" } → 204

GET  /api/v1/me/invitations
200 { "items": [ { "id", "organization": { "name" }, "role", "invitedBy": { "displayName" }, "expiresAt" } ] }
POST /api/v1/me/invitations/{invitationId}/accept → 200 (igual ao accept por token)
POST /api/v1/me/invitations/{invitationId}/decline → 204
```

## 11. Impacto no modelo de dados
- Funções `SECURITY DEFINER` em `orgs` (TEN-002 §11): `find_invitation_by_token_hash(bytea)` e `pending_invitations_for_email(text)`, retornando apenas as colunas necessárias, com `search_path` fixo.
- A gravação do aceite ocorre com `app.org_id` = org do convite (obtido pela função), dentro de transação, sob RLS normal.
- `memberships.invitation_id`.

## 12. Autorização e segurança
- Preview e decline anônimos: o token (256 bits) é a credencial; rate limit `auth-token-ip`.
- Accept exige sessão **e** correspondência de e-mail verificado: um link encaminhado a outra pessoa não permite entrar.
- O preview revela o nome da org a quem tem o link — aceito, pois o link foi enviado pela própria org.
- Ameaças: aceite por terceiro com link encaminhado (BR-04), replay (uso único + atualização condicional), enumeração de convites por e-mail (lista só para o próprio e-mail verificado).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Máquina de estados do convite (aceitar/recusar/expirar) | Unit | FR-04, FR-07 |
| Preview e aceite por token, todos os estados | Integração API | AC-01–07, AC-10, AC-11 |
| Concorrência de aceite | Integração (paralelo) | AC-08 |
| Re-entrada após remoção | Integração | AC-09 |
| Meus convites e IDOR | Integração API | AC-12, AC-13 |
| Funções `SECURITY DEFINER` (colunas retornadas, `search_path`) | Integração de schema | §11 |
| Página de convite (estados, token fora da URL/storage) | Componente | AC-15, AC-16 |
| Jornada de referência | E2E | AC-14 |

## 14. Dependências e riscos
Risco: confusão de contas (usuário logado com outro e-mail) → FR-03 e mensagem com e-mail mascarado.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
