# 06 — Autenticação: visão geral e conceitos compartilhados

| Campo | Valor |
|---|---|
| Status | Em revisão |
| Última revisão | 2026-12-15 |
| ADRs relacionados (Fase C) | ADR-002 (modelo de autenticação), ADR-005 (mesma origem e CSRF) |

## 1. Specs desta área

| ID | Spec | Release | Milestone |
|---|---|---|---|
| [AUTH-001](AUTH-001-signup.md) | Cadastro com e-mail e senha | R1 | M1 |
| [AUTH-002](AUTH-002-email-verification.md) | Verificação de e-mail | R1 | M1 |
| [AUTH-003](AUTH-003-login-logout.md) | Login, logout e usuário atual | R1 | M1 |
| [AUTH-004](AUTH-004-password-recovery.md) | Recuperação e alteração de senha | R1 | M1 |
| [AUTH-005](AUTH-005-google-login.md) | Login com Google (OIDC) | R1 | M9 |
| [AUTH-006](AUTH-006-sessions-and-refresh.md) | Sessões, access token e refresh com rotação | R1 | M2 |
| [AUTH-007](AUTH-007-abuse-protection.md) | Proteção contra abuso | R1 | M1–M2 |
| [AUTH-008](AUTH-008-devices.md) | Gestão de sessões e dispositivos | R1 | M2 |
| [AUTH-009](AUTH-009-passkeys-future.md) | Passkeys/WebAuthn (preparação) | Futuro | — |
| [AUTH-010](AUTH-010-reauthentication.md) | Reautenticação recente para operações sensíveis | R1 | M2 |

## 2. Modelo de sessão (resumo normativo)

```mermaid
sequenceDiagram
    participant B as Navegador (SPA)
    participant A as API
    participant D as PostgreSQL
    B->>A: GET /api/v1/auth/csrf
    A-->>B: cookie XSRF-TOKEN (legível por JS)
    B->>A: POST /api/v1/auth/login + X-XSRF-TOKEN
    A->>D: valida credenciais, cria sessão + refresh token (hash)
    A-->>B: Set-Cookie __Host-nx_at (JWT 10 min) + __Secure-nx_rt (opaco)
    Note over B,A: requests normais enviam __Host-nx_at automaticamente
    B->>A: GET /api/v1/orgs/... (access expirado)
    A-->>B: 401 auth.token_expired
    B->>A: POST /api/v1/auth/refresh + X-XSRF-TOKEN (envia __Secure-nx_rt)
    A->>D: marca token usado (condicional), emite novo na mesma família
    A-->>B: novos cookies
    B->>A: repete o request original
```

### 2.1 Cookies

| Cookie | Conteúdo | Atributos | Lido por JS |
|---|---|---|---|
| `__Host-nx_at` | Access token (JWT) | `HttpOnly; Secure; SameSite=Strict; Path=/`; `Max-Age` = validade do JWT | Não |
| `__Secure-nx_rt` | Refresh token opaco | `HttpOnly; Secure; SameSite=Strict; Path=/api/v1/auth`; `Max-Age` = validade restante da sessão | Não |
| `XSRF-TOKEN` | Token antiforgery (par do cookie interno do ASP.NET Antiforgery) | `Secure; SameSite=Strict; Path=/` | Sim (enviado no header `X-XSRF-TOKEN`) |

O `Path=/api/v1/auth` do refresh limita o envio aos endpoints de sessão (refresh e logout); os demais requests nunca o carregam.

### 2.2 Access token
- JWT assinado com chave fora do repositório, identificada por `kid` e rotacionável. O algoritmo é decidido no ADR-002.
- Claims: `sub` (user id), `sid` (session id), `iat`, `exp`, `jti`. **Sem e-mail, org ou papel**: org e papel são resolvidos por request (TEN-002).
- Validade: 10 min (configurável 5–15).
- Além da assinatura e do `exp`, o servidor exige que a sessão `sid` esteja ativa (cache de até 30 s, D-010).

### 2.3 Refresh token
- 256 bits aleatórios, codificados em base64url; armazenado como SHA-256.
- Pertence a uma sessão (família). Cada uso válido gera o próximo token e marca o anterior como usado.
- Expiração da sessão: inatividade de 14 dias (deslizante) e idade máxima de 30 dias (absoluta). Ambas configuráveis.

### 2.4 CSRF
- Todo `POST/PUT/PATCH/DELETE` em `/api/**` exige `X-XSRF-TOKEN` válido, **inclusive** login, cadastro e refresh. Exceção: webhooks de pagamento, autenticados por assinatura (BIL-003).
- `GET /api/v1/auth/csrf` emite/renova o par antiforgery; a SPA chama no boot e após login/logout.
- `SameSite=Strict` é a primeira barreira; o antiforgery é a segunda.

### 2.5 Mesma origem e HTTPS local
- A SPA e a API respondem na mesma origem (D-004): em dev, `https://localhost:5173` com proxy `/api` → Kestrel; no Compose completo, a API serve a SPA.
- Sem CORS com credenciais. Em produção futura, CORS continua desabilitado.
- HTTPS local com certificado de desenvolvimento (D-005).

## 3. Endpoints da área (contrato de intenção)

| Método | Rota | Spec | Autenticação |
|---|---|---|---|
| GET | `/api/v1/auth/csrf` | 06 §2.4 | Anônimo |
| POST | `/api/v1/auth/signup` | AUTH-001 | Anônimo |
| POST | `/api/v1/auth/email/verify` | AUTH-002 | Anônimo |
| POST | `/api/v1/auth/email/resend` | AUTH-002 | Anônimo |
| POST | `/api/v1/auth/login` | AUTH-003 | Anônimo |
| POST | `/api/v1/auth/logout` | AUTH-003 | Sessão (tolerante) |
| GET | `/api/v1/auth/me` | AUTH-003 | Autenticado |
| POST | `/api/v1/auth/password/forgot` | AUTH-004 | Anônimo |
| POST | `/api/v1/auth/password/reset` | AUTH-004 | Anônimo |
| POST | `/api/v1/auth/password/change` | AUTH-004 | Autenticado |
| GET | `/api/v1/auth/external/google/start` | AUTH-005 | Anônimo/Autenticado |
| GET | `/api/v1/auth/external/google/callback` | AUTH-005 | Handler OIDC |
| GET | `/api/v1/auth/external/google/complete` | AUTH-005 | Cookie temporário `External` |
| DELETE | `/api/v1/auth/external/google` | AUTH-005 | Autenticado |
| POST | `/api/v1/auth/refresh` | AUTH-006 | Refresh cookie |
| POST | `/api/v1/auth/reauthenticate` | AUTH-010 | Autenticado |
| GET | `/api/v1/auth/sessions` | AUTH-008 | Autenticado |
| DELETE | `/api/v1/auth/sessions/{sessionId}` | AUTH-008 | Autenticado |
| POST | `/api/v1/auth/sessions/revoke-others` | AUTH-008 | Autenticado |

## 4. Códigos de erro da área

Todos em `application/problem+json` (RFC 9457) com `code` e `traceId` (ver `12-api-contracts`).

| Código | HTTP | Significado |
|---|---|---|
| `validation.failed` | 400 | Campos inválidos (`errors` por campo) |
| `csrf.invalid` | 400 | Token antiforgery ausente/inválido |
| `auth.invalid_credentials` | 401 | Credenciais inválidas **ou** conta bloqueada temporariamente (mensagem única) |
| `auth.email_not_verified` | 403 | Senha correta, e-mail não verificado |
| `auth.unauthenticated` | 401 | Sem access token válido |
| `auth.token_expired` | 401 | Access token expirado (o cliente deve tentar refresh) |
| `auth.session_invalid` | 401 | Sessão revogada/expirada ou refresh inválido; cookies limpos |
| `auth.refresh_superseded` | 409 | Refresh concorrente perdeu a corrida dentro da janela de tolerância; o cliente repete o request original |
| `auth.token_invalid` | 400 | Token de verificação/reset inválido, expirado ou já usado (mensagem única) |
| `auth.password_policy` | 400 | Senha não atende à política (detalhe em `errors`) |
| `auth.current_password_invalid` | 400 | Senha atual incorreta na troca de senha |
| `auth.reauthentication_required` | 403 | Operação sensível exige reautenticação recente (AUTH-010) |
| `auth.password_not_set` | 409 | Troca de senha em conta sem senha (só Google) |
| `auth.captcha_required` | 400 | CAPTCHA exigido e ausente/inválido (somente com a flag ligada) |
| `resource.not_found` | 404 | Recurso inexistente ou não pertencente ao usuário/org (código global) |
| `auth.external_login_failed` | — | Falha no login externo (redireciona para a SPA com `?error=`) |
| `auth.external_unlink_forbidden` | 409 | Desvincular Google deixaria a conta sem método de login |
| `rate_limited` | 429 | Limite de requisições excedido (`Retry-After`) |

## 5. Modelo de dados da área (visão)

```mermaid
erDiagram
    USERS ||--o{ USER_EXTERNAL_LOGINS : tem
    USERS ||--o{ USER_TOKENS : "verificação/reset"
    USERS ||--o{ SESSIONS : possui
    SESSIONS ||--o{ REFRESH_TOKENS : "família"
    USERS {
        uuid id PK
        text email "original para exibição"
        text email_normalized UK
        bool email_verified
        text password_hash "nulo se só Google"
        text display_name
        text security_stamp
        int failed_login_count
        timestamptz lockout_end
        text terms_version
        timestamptz terms_accepted_at
        text status "PendingVerification|Active|Deleted"
        timestamptz created_at
    }
    USER_TOKENS {
        uuid id PK
        uuid user_id FK
        text purpose "EmailVerification|PasswordReset"
        bytea token_hash UK
        timestamptz expires_at
        timestamptz consumed_at
        timestamptz created_at
    }
    USER_EXTERNAL_LOGINS {
        uuid id PK
        uuid user_id FK
        text provider
        text provider_subject
        text email_at_link
        timestamptz created_at
    }
    SESSIONS {
        uuid id PK
        uuid user_id FK
        text device_label
        text user_agent
        inet created_ip
        inet last_ip
        text auth_method "password|google"
        timestamptz created_at
        timestamptz last_seen_at
        timestamptz idle_expires_at
        timestamptz absolute_expires_at
        timestamptz revoked_at
        text revoke_reason
    }
    REFRESH_TOKENS {
        uuid id PK
        uuid session_id FK
        bytea token_hash UK
        timestamptz created_at
        timestamptz used_at
        uuid replaced_by_id
    }
```

Os nomes são de intenção; o schema final (`identity.*`), índices e constraints ficam em `05-data-model`. Conforme o ADR-002, o schema `identity` é **próprio**: do ASP.NET Core Identity reaproveitam-se apenas o `PasswordHasher`, os handlers de autenticação e o Antiforgery (sem `UserManager`/`SignInManager`/tabelas `AspNet*`).

## 6. Auditoria de segurança

Eventos de identidade **não pertencem a uma org**: são gravados como eventos de auditoria de usuário (`organization_id` nulo, escopo `user`) e ficam visíveis ao próprio usuário (AUD-002). Ações: `user.signed_up`, `user.email_verified`, `user.logged_in`, `user.login_failed` (somente contagem agregada por conta, sem senha), `user.logged_out`, `user.password_reset`, `user.password_changed`, `user.session_revoked`, `user.refresh_reuse_detected`, `user.external_login_linked`, `user.external_login_unlinked`, `user.reauthenticated`.
