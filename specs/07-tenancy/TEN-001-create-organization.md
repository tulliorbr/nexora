# TEN-001 — Criar organização (onboarding)

| Campo | Valor |
|---|---|
| ID | TEN-001 |
| Status | Em revisão |
| Release / Milestone | R1 / M3 |
| Dependências | AUTH-003, TEN-002, BIL-001 (plano Free), AUD-001 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que um usuário autenticado crie uma organização, tornando-se seu Owner inicial, com plano Free.

## 2. Contexto e escopo
- **Dentro:** tela de onboarding (primeira org) e criação de orgs adicionais, sugestão e verificação de slug, criação atômica de org + membership Owner + assinatura Free + auditoria.
- **Fora:** convites durante o onboarding (opcional na UI, mas executados por MEM-001), importação de membros, escolha de plano Paid na criação (feita depois em BIL).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Usuário autenticado | E-mail verificado (garantido pelo login, D-008); abaixo do limite TEN-P-04 |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| TEN-001.FR-01 | Coletar nome da org; sugerir slug derivado do nome (minúsculas, sem acentos, espaços → hífen) editável. | MUST |
| TEN-001.FR-02 | Verificar disponibilidade do slug durante a digitação (`slug-availability`, debounce 300 ms) — informativo; a criação revalida. | MUST |
| TEN-001.FR-03 | Criar, numa única transação: `organizations` (`Active`), `memberships` (Owner, `Active`, `joined_at=now`), assinatura Free (BIL-001), evento `org.created` e `member.joined` (AUD-001). | MUST |
| TEN-001.FR-04 | O id da org é gerado pela aplicação (UUIDv7) e definido em `app.org_id` antes dos inserts, satisfazendo o `WITH CHECK` do RLS sem bypass (README §2.3). | MUST |
| TEN-001.FR-05 | Aceitar `Idempotency-Key`: repetição em 24 h devolve a mesma resposta sem criar outra org (NFR-CON-04). | MUST |
| TEN-001.FR-06 | Após criar, atualizar `users.last_active_organization_id` e a SPA navegar para `/o/{slug}` (dashboard). | MUST |
| TEN-001.FR-07 | Onboarding: usuário sem orgs é levado a `/onboarding`; se tiver convites pendentes para o seu e-mail (MEM-002), eles aparecem antes do formulário com a opção "aceitar convite" ou "criar minha organização". | MUST |
| TEN-001.FR-08 | Usuário com orgs pode criar outra pelo seletor de organizações ("Nova organização"). | MUST |

## 5. Regras de negócio
- **TEN-001.BR-01 — Nome:** 2 a 100 caracteres após trim; sem caracteres de controle. Não precisa ser único.
- **TEN-001.BR-02 — Slug:** BR-16 (único global, `[a-z0-9-]{3,48}`, sem hífen inicial/final ou duplo, lista reservada: `api, app, admin, auth, login, logout, signup, settings, onboarding, invitations, o, www, nexora, help, support, billing, static, assets, status, docs, new`).
- **TEN-001.BR-03 — Limite de criação:** no máximo 5 orgs não excluídas com `created_by_user_id = usuário` (TEN-P-04). Verificado com lock do registro do usuário (`SELECT … FOR UPDATE` em `identity.users`) para ser seguro sob concorrência.
- O criador é Owner; BR-01 passa a valer a partir da criação.

## 6. NFR relevantes
NFR-SEC-01, NFR-CON-01, NFR-CON-02, NFR-CON-04, NFR-A11Y-01/03.

## 7. Fluxos
### 7.1 Principal
1. Login sem orgs → `/onboarding` → informa "Acme Ltda" → slug sugerido `acme-ltda` (disponível ✓).
2. SPA envia `POST /api/v1/orgs` com `Idempotency-Key`.
3. API valida, bloqueia o registro do usuário, verifica BR-03, gera id, abre transação com `app.org_id`, insere org, membership, assinatura Free e auditoria, comita.
4. 201 → SPA navega para `/o/acme-ltda`.

### 7.2 Alternativos
- **A1 — slug ocupado entre a verificação e a criação:** 409 `org.slug_taken`; a SPA mantém os dados e sugere `acme-ltda-2`.
- **A2 — convites pendentes:** FR-07.

## 8. Cenários de erro e limites
| Situação | HTTP | Código | Comportamento |
|---|---|---|---|
| Nome/slug inválido ou reservado | 400 | `validation.failed` | `errors.name`/`errors.slug` |
| Slug em uso (inclusive corrida) | 409 | `org.slug_taken` | Constraint única tratada, sem 500 |
| Limite de criação atingido | 409 | `org.creation_limit_reached` | Mensagem com o limite |
| Sem CSRF | 400 | `csrf.invalid` | — |
| Repetição com mesma `Idempotency-Key` e corpo diferente | 409 | `idempotency.key_reused` | Nada criado |

## 9. Critérios de aceite
- **TEN-001.AC-01** — Dado usuário sem orgs, quando crio "Acme" com slug `acme`, então recebo 201 com `id`, `slug`, `role=Owner`; existe membership Owner `Active`, assinatura Free e os eventos `org.created` e `member.joined`.
- **TEN-001.AC-02** — Dado slug `api` ou `Acme!`, então recebo 400 com erro em `slug`.
- **TEN-001.AC-03** — Dadas duas criações simultâneas com o mesmo slug por usuários diferentes, então exatamente uma retorna 201 e a outra 409 `org.slug_taken`.
- **TEN-001.AC-04** — Dado usuário que já criou 5 orgs, quando cria a 6ª, então recebo 409 `org.creation_limit_reached`; dadas 3 requisições paralelas quando faltava 1 vaga, então exatamente uma é criada.
- **TEN-001.AC-05** — Dada a mesma `Idempotency-Key` enviada duas vezes, então só uma org existe e as respostas são iguais.
- **TEN-001.AC-06** — Dada falha forçada após inserir a membership (teste), então nada persiste: nem org, nem membership, nem auditoria (NFR-CON-01).
- **TEN-001.AC-07** — A criação funciona com a conexão `nexora_app` (sem `BYPASSRLS`) — o teste roda com o role real.
- **TEN-001.AC-08** — Após criar, `GET /api/v1/me` retorna `lastActiveOrganizationId` igual à nova org.
- **TEN-001.AC-09** — Dado usuário sem orgs e com convite pendente para seu e-mail, quando acessa o onboarding, então vê o convite antes do formulário (E2E).
- **TEN-001.AC-10** — Formulário sem violações axe *serious/critical*; status de disponibilidade do slug anunciado via `aria-live`.

## 10. Contratos
```
POST /api/v1/orgs
Idempotency-Key: 6f1c…
{ "name": "Acme Ltda", "slug": "acme-ltda", "timezone": "America/Sao_Paulo" }
201 Location: /api/v1/orgs/{id}
{ "id": "…", "name": "Acme Ltda", "slug": "acme-ltda", "status": "Active", "timezone": "America/Sao_Paulo",
  "myRole": "Owner", "plan": { "code": "free" } }

GET /api/v1/orgs/slug-availability?slug=acme-ltda
200 { "slug": "acme-ltda", "available": true, "reason": null }   // reason: "taken" | "reserved" | "invalid"
```
`slug-availability` tem rate limit (`api-authenticated` + 30/min por usuário) para não servir de enumeração em massa.

## 11. Impacto no modelo de dados
`orgs.organizations`, `orgs.memberships`, `billing.subscriptions` (BIL-001), `audit.audit_events`, `infra.idempotency_keys` (chave, usuário, hash do corpo, resposta, expira em 24 h).

## 12. Autorização e segurança
- Autenticado; não exige membership (não há tenant ainda).
- Org criada sempre com o usuário autenticado como Owner; nenhum campo do request define o dono.
- Auditoria: `org.created` (nome, slug), `member.joined` (role Owner, origem `creation`).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Geração de slug a partir do nome (acentos, símbolos, tamanho) | Unit (C# e TS) | FR-01 |
| Validação de slug (regex, reservados) | Unit | BR-02 |
| Criação completa e atômica | Integração (Postgres real, role `nexora_app`) | AC-01, AC-06, AC-07 |
| Corrida de slug e limite | Integração (concorrência) | AC-03, AC-04 |
| Idempotência | Integração | AC-05 |
| Formulário de onboarding (sugestão, disponibilidade, erros) | Componente | FR-02, AC-10 |
| Cadastro → login → onboarding → dashboard | E2E | Fluxo 7.1, AC-09 |

## 14. Dependências e riscos
Depende do contrato de BIL-001 para criar a assinatura Free. Risco: squatting de slugs → limite de criação e lista reservada.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 2 |
