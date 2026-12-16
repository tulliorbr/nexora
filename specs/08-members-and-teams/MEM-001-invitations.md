# MEM-001 — Convites: criar, reenviar, cancelar e listar

| Campo | Valor |
|---|---|
| ID | MEM-001 |
| Status | Em revisão |
| Release / Milestone | R1 / M4 |
| Dependências | TEN-002, AUTHZ-002, BIL-001, AUD-001, Notifications (outbox) |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que Owners e Admins convidem pessoas por e-mail para a organização com um papel definido, respeitando limites do plano e sem duplicidades.

## 2. Contexto e escopo
- **Dentro:** criar, reenviar, cancelar e listar convites; e-mail de convite; materialização de expirados; retenção.
- **Fora:** aceite/recusa (MEM-002); convites em massa/CSV (futuro); link de convite genérico sem e-mail (futuro).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Owner, Admin | Membership `Active`; org `Active` |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| MEM-001.FR-01 | Criar convite com `email` e `role`; papel ≤ papel do ator (BR-03); `Owner` só por Owner (MEM-P-02). | MUST |
| MEM-001.FR-02 | Em uma transação com lock da linha da org: (a) materializar como `Expired` convite `Pending` vencido para o mesmo e-mail; (b) rejeitar se já houver membership `Active`/`Suspended` com usuário de e-mail igual (BR-06); (c) rejeitar se houver convite `Pending` válido (BR-06); (d) verificar limite de membros (BR-07); (e) inserir convite com token (256 bits, só hash), `expires_at = now + 7 d` (BR-05); (f) outbox com e-mail; (g) auditoria `invitation.created`. | MUST |
| MEM-001.FR-03 | E-mail de convite: nome da org, nome de quem convidou, papel, validade, botão para `/invitations/accept#token=…`. Não informa se o destinatário já tem conta. | MUST |
| MEM-001.FR-04 | Reenviar: só `Pending`; gera novo token (invalida o anterior), renova `expires_at = now + 7 d`, incrementa `resend_count`, atualiza `last_sent_at`; intervalo mínimo de 60 s; máximo 5 reenvios; auditoria `invitation.resent`. Convite `Expired` não é reenviado (cria-se outro). | MUST |
| MEM-001.FR-05 | Cancelar: só `Pending` → `Canceled` (`cancel_reason=manual`, `finalized_at=now`); auditoria `invitation.canceled`; libera a vaga do limite. | MUST |
| MEM-001.FR-06 | Listar convites da org com filtro `status` (padrão `Pending`), paginação por cursor (`created_at desc, id`), mostrando e-mail, papel, status efetivo (vencido aparece como `Expired` mesmo antes do job), quem convidou, criado em, expira em, reenvios. | MUST |
| MEM-001.FR-07 | Job (role `nexora_system`) a cada hora materializa `Pending` vencidos em `Expired` e apaga convites finalizados há mais de 30 dias (NFR-PRIV-02). | MUST |
| MEM-001.FR-08 | Aceitar `Idempotency-Key` na criação. | MUST |
| MEM-001.FR-09 | UI: em Membros → Convites: diálogo "Convidar" (e-mail + papel limitado às opções permitidas), lista com ações Reenviar/Cancelar com confirmação, mensagem clara de limite com link para o plano (para Owner). | MUST |

## 5. Regras de negócio
BR-03, BR-05, BR-06, BR-07, BR-14 (normalização de e-mail), BR-17. MEM-P-02.

## 6. NFR relevantes
NFR-CON-02 (limite e unicidade sob concorrência), NFR-CON-04, NFR-SEC-06, NFR-PERF-02.

## 7. Fluxos
### 7.1 Principal
Admin → "Convidar" → `bruno@ex.com`, Member → `POST /invitations` → 201 → e-mail enviado pelo worker → convite aparece na lista como Pendente.

### 7.2 Alternativos
- **A1 — já existe pendente:** 409 `invitation.already_pending`; a UI oferece "Reenviar".
- **A2 — limite atingido:** 409 `plan.limit_reached`; Owner vê link "Fazer upgrade"; Admin vê "Peça a um Owner para alterar o plano".

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Sem `members.invite` | 403 | `authz.forbidden` |
| Papel acima do permitido | 403 | `authz.insufficient_rank` |
| E-mail inválido / papel inexistente | 400 | `validation.failed` |
| Já é membro (ativo ou suspenso) | 409 | `invitation.already_member` |
| Convite pendente existente | 409 | `invitation.already_pending` |
| Limite do plano | 409 | `plan.limit_reached` |
| Reenviar/cancelar não pendente | 409 | `invitation.not_pending` |
| Reenvio < 60 s / > 5 reenvios | 409 | `invitation.resend_too_soon` / `invitation.resend_limit` |
| Convite de outra org | 404 | `resource.not_found` |
| Org pendente de exclusão | 409 | `org.pending_deletion` |
| Rate limit (50 convites/hora por org) | 429 | `rate_limited` |

## 9. Critérios de aceite
- **MEM-001.AC-01** — Dado Admin em org com vaga, quando convida `Bruno@Ex.com ` como Member, então recebe 201, o convite fica `Pending` com `email_normalized=bruno@ex.com`, expira em 7 d, o token só existe como hash, há e-mail na outbox e evento `invitation.created`.
- **MEM-001.AC-02** — Dado Admin, quando convida com papel Owner, então recebe 403 `authz.insufficient_rank`; dado Owner, recebe 201.
- **MEM-001.AC-03** — Dado Manager ou Member, quando tenta convidar, então recebe 403 `authz.forbidden`.
- **MEM-001.AC-04** — Dado e-mail de um membro ativo ou suspenso, então recebe 409 `invitation.already_member`.
- **MEM-001.AC-05** — Dado convite pendente válido para o e-mail, então recebe 409 `invitation.already_pending`; dado convite pendente **vencido**, então o antigo vira `Expired` e o novo é criado.
- **MEM-001.AC-06** — Dada org Free com 4 membros e 1 convite pendente (limite 5), quando convida mais um, então recebe 409 `plan.limit_reached` com `limit=5, current=5`.
- **MEM-001.AC-07** — Dada org com 1 vaga, quando 5 convites para e-mails diferentes são enviados em paralelo, então exatamente 1 é criado e 4 recebem `plan.limit_reached`.
- **MEM-001.AC-08** — Dados 5 convites paralelos para o **mesmo** e-mail, então exatamente 1 é criado e os demais recebem `invitation.already_pending`.
- **MEM-001.AC-09** — Dado reenvio, então o token anterior deixa de funcionar no aceite (MEM-002), o novo funciona, `expires_at` é renovado e `invitation.resent` é gravado; um 2º reenvio em < 60 s recebe `invitation.resend_too_soon`; o 6º reenvio recebe `invitation.resend_limit`.
- **MEM-001.AC-10** — Dado cancelamento, então o convite fica `Canceled`, a vaga é liberada (novo convite cabe no limite) e o token não é mais aceito.
- **MEM-001.AC-11** — Dada a listagem com convite vencido não materializado, então ele aparece com `status=Expired`; o job o materializa e apaga finalizados com mais de 30 dias.
- **MEM-001.AC-12** — Dado convite de B, quando Admin de A tenta reenviar/cancelar via `/orgs/A/invitations/{idDeB}`, então recebe 404 e nada muda.
- **MEM-001.AC-13** — Na UI, o seletor de papel do diálogo mostra só papéis permitidos ao ator; erros 409 são exibidos em linguagem clara; sem violações axe *serious/critical*.

## 10. Contratos
```
POST /api/v1/orgs/{orgId}/invitations
Idempotency-Key: …
{ "email": "bruno@ex.com", "role": "Member" }
201 { "id", "email": "bruno@ex.com", "role": "Member", "status": "Pending", "expiresAt", "invitedBy": { "membershipId", "displayName" }, "resendCount": 0, "createdAt" }

GET /api/v1/orgs/{orgId}/invitations?status=Pending&limit=25&cursor=…
200 { "items": [ … ], "nextCursor": "…" | null }

POST   /api/v1/orgs/{orgId}/invitations/{invitationId}/resend → 200 (convite atualizado)
DELETE /api/v1/orgs/{orgId}/invitations/{invitationId} → 204
```
`409 plan.limit_reached` traz `{ "resource": "members", "limit": 5, "current": 5 }`.

## 11. Impacto no modelo de dados
`orgs.invitations` (README da área §5), com RLS por org.

## 12. Autorização e segurança
- `members.invite` para criar/reenviar/cancelar; `invitations.read` para listar (Owner, Admin).
- Token nunca retornado pela API nem registrado em log; só existe no e-mail.
- Auditoria: `invitation.created`, `invitation.resent`, `invitation.canceled`, com `emailMasked` nos metadados, conforme o catálogo de AUD-001. O e-mail completo fica na própria tabela `invitations`, visível a quem tem `invitations.read`, e é dado pessoal mapeado em PRIV-001.
- Abuso: rate limit por org e por ator; e-mails só para endereços digitados por admins autenticados.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Regras de papel permitido por ator | Unit | FR-01 |
| Status efetivo (Pending vencido → Expired) | Unit | FR-06 |
| Criar/reenviar/cancelar e erros | Integração API | AC-01–06, AC-09, AC-10 |
| Concorrência de limite e unicidade | Integração (paralelo) | AC-07, AC-08 |
| Job de expiração/retenção com relógio falso | Integração | AC-11 |
| Isolamento | Integração (suíte TEN-002) | AC-12 |
| Diálogo e lista | Componente + E2E | AC-13 |

## 14. Dependências e riscos
Depende de BIL-001 para obter o limite vigente. Risco: spam via convites → rate limit e limite de plano.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
