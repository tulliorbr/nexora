# API-000 — Convenções de contratos REST

| Campo | Valor |
|---|---|
| ID | API-000 |
| Status | Em revisão |
| Última revisão | 2026-12-15 |
| ADR relacionado (Fase C) | ADR-010 (cliente TypeScript gerado do OpenAPI) |

Normativo para todos os endpoints. Specs de funcionalidade descrevem o **contrato de intenção**; o documento OpenAPI gerado pela API é a fonte final e é verificado no CI.

## 1. Princípios
1. Recursos no plural, `kebab-case` nas rotas, `camelCase` no JSON.
2. Prefixo `/api/v1`. Uma nova versão (`/api/v2`) só quando houver quebra de contrato; mudanças aditivas (novos campos opcionais, novos endpoints, novos códigos de erro) não quebram.
3. Recursos de tenant **sempre** sob `/api/v1/orgs/{orgId}/…` (TEN-002). O `orgId` é seletor; o servidor valida o membership (BR-11).
4. Recursos do usuário autenticado sob `/api/v1/me/…`; identidade e sessão sob `/api/v1/auth/…`.
5. Sem endpoints que aceitem `organizationId`/`tenantId` no corpo para decidir escopo; se o campo aparecer no corpo, ele é **ignorado** ou causa 400 (definido por endpoint; padrão: ignorado e testado).

## 2. Métodos e status
| Operação | Método | Sucesso |
|---|---|---|
| Ler recurso / lista | GET | 200 |
| Criar | POST | 201 + `Location` + corpo do recurso |
| Ação/comando (não-CRUD) | POST `/recurso/{id}/acao` (ex.: `/invitations/{id}/resend`) | 200 com corpo ou 204 |
| Atualização parcial | PATCH (JSON merge simples, campos opcionais) | 200 com recurso |
| Remover | DELETE | 204 |
| Aceito para processamento assíncrono | POST | 202 |

Status de erro: 400 (validação/sintaxe/CSRF), 401 (não autenticado), 403 (autenticado e membro, sem permissão), 404 (inexistente **ou** fora do escopo do usuário/org), 409 (conflito de estado/regra de negócio/concorrência), 412 (pré-condição `If-Match` falhou), 413, 415, 422 (não usado — regras de negócio usam 409, validação usa 400), 429, 500, 503.

**Regra 403 × 404:** se o usuário não tem membership ativo na org da rota → 404 para qualquer recurso dela. Se tem membership mas não tem a permissão → 403 `authz.forbidden`. Recurso de outra org referenciado por id dentro da org correta → 404.

## 3. Modelo de erro (RFC 9457)
Todas as respostas de erro: `Content-Type: application/problem+json`.
```json
{
  "type": "https://nexora.local/problems/plan-limit-reached",
  "title": "Limite do plano atingido",
  "status": 409,
  "detail": "Seu plano permite até 5 membros. Remova membros ou faça upgrade.",
  "instance": "/api/v1/orgs/0193…/invitations",
  "code": "plan.limit_reached",
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "errors": { "email": ["…"] },
  "limit": "members", "current": 5, "max": 5
}
```
- `code`: estável, `dominio.motivo` em `snake_case`; o cliente decide comportamento por `code`, nunca por `title`/`detail`.
- `title`/`detail`: pt-BR, para humanos; podem mudar sem quebrar contrato.
- `errors`: só em `validation.failed` (e `auth.password_policy`), chaves = caminho do campo em `camelCase` (`members[0].role`).
- Extensões específicas são documentadas no catálogo (§4).
- `type` é URI estável por código (não precisa resolver).

## 4. Catálogo global de códigos de erro

### 4.1 Genéricos
| Código | HTTP | Uso |
|---|---|---|
| `validation.failed` | 400 | Validação de entrada (`errors`) |
| `request.malformed` | 400 | JSON inválido / tipo errado |
| `request.too_large` | 413 | Corpo acima do limite |
| `request.unsupported_media_type` | 415 | Content-Type não suportado |
| `csrf.invalid` | 400 | Antiforgery ausente/inválido |
| `resource.not_found` | 404 | Inexistente ou fora do escopo |
| `concurrency.conflict` | 409 | `If-Match` divergente ou conflito de versão no save |
| `concurrency.precondition_required` | 428 | `If-Match` ausente em recurso versionado |
| `idempotency.key_reused` | 409 | Mesma `Idempotency-Key` com corpo diferente |
| `idempotency.in_progress` | 409 | Requisição original com a mesma chave ainda em processamento |
| `pagination.invalid_cursor` | 400 | Cursor adulterado, expirado ou de outra consulta |
| `rate_limited` | 429 | Limite de requisições (`Retry-After`) |
| `internal.error` | 500 | Erro inesperado (sem detalhes) |
| `service.unavailable` | 503 | Dependência crítica indisponível |

### 4.2 Autenticação e sessão (fonte: 06-authentication README §4)
`auth.invalid_credentials` (401), `auth.email_not_verified` (403), `auth.unauthenticated` (401), `auth.token_expired` (401), `auth.session_invalid` (401), `auth.refresh_superseded` (409), `auth.token_invalid` (400), `auth.password_policy` (400), `auth.current_password_invalid` (400), `auth.password_not_set` (409), `auth.external_login_failed` (redirect), `auth.external_unlink_forbidden` (409), `auth.captcha_required` (400), `auth.reauthentication_required` (403, PRIV-002).

### 4.3 Autorização, tenancy, membros e equipes (fonte: specs TEN/MEM/TEAM/AUTHZ — lote 2)
**As specs do lote 2 são autoritativas** para HTTP e semântica; lista sincronizada com os códigos que elas usam (revalidar na consolidação):
- Autorização: `authz.forbidden`, `authz.insufficient_rank`.
- Organização: `org.slug_taken`, `org.creation_limit_reached`, `org.pending_deletion`, `org.not_pending_deletion`, `org.deletion_confirmation_mismatch`, `org.last_owner`, `org.membership_suspended`.
- Convites: `invitation.invalid`, `invitation.expired`, `invitation.canceled`, `invitation.already_used`, `invitation.declined`, `invitation.not_pending`, `invitation.email_mismatch`, `invitation.already_pending`, `invitation.already_member`, `invitation.organization_unavailable`, `invitation.resend_limit`, `invitation.resend_too_soon`.
- Membros: `member.cannot_target_self`, `member.not_active`, `member.not_suspended`.
- Equipes: `team.name_taken`, `team.already_member`, `team.member_not_active`, `team.lead_requires_manager`.

### 4.4 Planos e billing (fonte: 11-plans-and-billing README §4)
`plan.limit_reached` (409, extensões `limit`, `current`, `max`), `billing.already_subscribed` (409), `billing.no_subscription` (409), `billing.provider_unavailable` (503), `webhook.invalid_signature` (400), `webhook.unknown_provider` (404).

### 4.5 Privacidade (fonte: 16-privacy-lgpd)
`account.deletion_blocked` (409, extensão `blockers`), `export.too_large` (413).

Teste de contrato: todo `code` emitido pela API pertence a este catálogo (enum central no código), e todo código do enum aparece aqui.

## 5. Formatos
| Tipo | Formato |
|---|---|
| IDs | UUIDv7 em string canônica minúscula (`0193b0c2-…`) |
| Datas/horas | ISO 8601 UTC com `Z` e milissegundos (`2026-12-15T13:45:00.123Z`); o servidor armazena `timestamptz` |
| Datas sem hora | `YYYY-MM-DD` |
| Enums | `PascalCase` para estados de domínio (`Active`, `Pending`), `snake_case` para códigos; documentados no OpenAPI como `enum` |
| Dinheiro | inteiro em centavos + `currency` ISO 4217 |
| Nulos | campos opcionais ausentes ou `null` (documentado); listas vazias são `[]`, nunca `null` |

## 6. Paginação
- **Cursor (keyset)** para listas potencialmente grandes (auditoria, membros, convites, equipes): `?limit=25&cursor=<opaco>`; resposta `{ "items": [...], "nextCursor": "…" | null }`. Campos adicionais de contexto podem aparecer no envelope (ex.: `retentionDays` na auditoria, `total` só onde barato e útil — membros/equipes de uma org, que são limitados pelo plano).
- `limit` padrão 25, mínimo 1, máximo 100.
- Cursor = base64url de `{ v: 1, k: [chaves de ordenação do último item], f: hash dos filtros, exp }` + HMAC-SHA256 com chave do servidor. Alterado, expirado (24 h) ou usado com filtros diferentes → `pagination.invalid_cursor`.
- Ordenação estável sempre com desempate por `id`.
- Listas pequenas e limitadas (sessões ≤ 20, planos) não paginam.

## 7. Idempotência (`Idempotency-Key`)
- Aceita em POSTs sensíveis marcados no OpenAPI (`x-idempotent: true`): criar org, criar convite, reenviar convite, checkout, criar equipe.
- Chave: string 1–255 caracteres (recomendado UUID), escopo `(user_id, método, rota)`.
- Primeira requisição: processa e armazena status + corpo da resposta por 24 h (`infra.idempotency_keys`, apagado por job).
- Repetição com mesmo corpo (hash SHA-256 do corpo canônico) → mesma resposta (status e corpo), header `Idempotency-Replayed: true`, sem efeitos colaterais nem auditoria nova.
- Repetição com corpo diferente → 409 `idempotency.key_reused`. Repetição enquanto a original processa → 409 `idempotency.in_progress`.
- Respostas 5xx não são armazenadas (o cliente pode tentar de novo).

## 8. Concorrência otimista
- Recursos editáveis (org, membership, equipe) expõem `version` (inteiro, mapeado de `xmin` ou coluna de versão) no corpo e `ETag: "<version>"` no GET.
- PATCH/DELETE de recursos versionados (organização, membership, equipe e outros que exponham `ETag`) **exigem** `If-Match: "<version>"`: ausente → 428 `concurrency.precondition_required`; divergente ou conflito detectado no save → 409 `concurrency.conflict`. (Decisão de consolidação D-021.)
- A SPA sempre envia `If-Match` em edições de formulário e, em 412, recarrega e informa o usuário.

## 9. Segurança transversal dos contratos
- Cookies e CSRF conforme 06-authentication README §2.
- `Cache-Control: no-store` em todas as respostas `/api/**` autenticadas.
- Sem CORS (mesma origem, D-004).
- Limite global de corpo: 1 MB (exceções explícitas documentadas).
- Respostas nunca incluem campos internos (`password_hash`, `security_stamp`, `token_hash`, `xmin` bruto).

## 10. OpenAPI e cliente TypeScript
- Documento gerado por `Microsoft.AspNetCore.OpenApi` (OpenAPI 3.1) em build, versionado em `backend/openapi/nexora.v1.json`.
- UI de documentação Scalar em `/api/docs` **somente** em Development.
- Cada endpoint declara: `operationId` estável, tags por módulo, schemas de request/response, respostas de erro possíveis (com `code`s), segurança (cookie + CSRF), `x-permission` (permissão AUTHZ exigida) e `x-idempotent` quando aplicável.
- Frontend: tipos gerados com `openapi-typescript` em `frontend/src/api/schema.gen.ts`; cliente `openapi-fetch` com middlewares (CSRF, refresh, traceparent).
- **CI:** (1) gera o OpenAPI a partir do build e falha se diferir do arquivo versionado; (2) regenera os tipos TS e falha se diferirem; (3) `tsc --noEmit` garante que o frontend compila com o contrato atual; (4) detecção de quebra (ex.: `oasdiff breaking`) contra a branch principal falha se houver mudança incompatível sem nova versão.

## 11. Critérios de aceite
- **API-000.AC-01** — Todos os erros da suíte de integração têm `Content-Type: application/problem+json`, `code` do catálogo e `traceId`.
- **API-000.AC-02** — Teste enumera os endpoints e falha se algum não declarar autorização (NFR-SEC-02), `operationId`, ou respostas de erro.
- **API-000.AC-03** — Cursor adulterado/expirado/de outros filtros → 400 `pagination.invalid_cursor`.
- **API-000.AC-04** — Idempotência: repetição idêntica devolve a mesma resposta com `Idempotency-Replayed: true` e sem efeito colateral; corpo diferente → 409 `idempotency.key_reused`; duas requisições simultâneas com a mesma chave → uma processa, a outra 409 `idempotency.in_progress`.
- **API-000.AC-05** — `If-Match` divergente → 412; sem `If-Match` e com conflito → 409.
- **API-000.AC-06** — `organizationId` no corpo de qualquer endpoint de tenant não altera o escopo (teste parametrizado com o id de outra org).
- **API-000.AC-07** — CI falha quando o OpenAPI ou os tipos TS gerados divergem do versionado.
- **API-000.AC-08** — Datas retornadas estão em UTC com `Z`; IDs são UUIDv7 válidos.
- **API-000.AC-09** — Respostas autenticadas têm `Cache-Control: no-store`.
