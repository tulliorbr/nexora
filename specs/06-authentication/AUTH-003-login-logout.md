# AUTH-003 — Login, logout e usuário atual

| Campo | Valor |
|---|---|
| ID | AUTH-003 |
| Status | Em revisão |
| Release / Milestone | R1 / M1 |
| Dependências | AUTH-001, AUTH-002, AUTH-006, AUTH-007 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Autenticar usuários por e-mail e senha, criando uma sessão em cookies seguros, e encerrar a sessão de forma confiável.

## 2. Contexto e escopo
- **Dentro:** login, logout, `GET /me`, boot de sessão da SPA, redirecionamento pós-login, mapeamento de 401 na SPA.
- **Fora:** renovação/rotação (AUTH-006), lockout e rate limit (AUTH-007), Google (AUTH-005).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Usuário | Conta existente; para login, e-mail verificado (D-008) |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUTH-003.FR-01 | Login com e-mail + senha; sucesso cria sessão (AUTH-006), emite `__Host-nx_at` e `__Secure-nx_rt` e renova o par antiforgery. | MUST |
| AUTH-003.FR-02 | Falha por e-mail inexistente, senha errada ou conta bloqueada → mesma resposta `401 auth.invalid_credentials`. | MUST |
| AUTH-003.FR-03 | E-mail inexistente executa verificação contra um hash fictício (tempo uniforme). | MUST |
| AUTH-003.FR-04 | Senha correta + e-mail não verificado → `403 auth.email_not_verified`, sem sessão; a SPA oferece reenvio. | MUST |
| AUTH-003.FR-05 | Conta só com Google (sem senha) → resposta de credenciais inválidas (sem revelar); o usuário pode usar "Entrar com Google" ou definir senha via recuperação. | MUST |
| AUTH-003.FR-06 | Login bem-sucedido zera o contador de falhas e re-hasheia a senha se o algoritmo/iterações mudaram. | MUST |
| AUTH-003.FR-07 | Resposta de login retorna o resumo do usuário e as organizações ativas, para a SPA decidir o destino. | MUST |
| AUTH-003.FR-08 | Destino pós-login: `returnUrl` local validado → última org usada (se membership ativo) → seletor (2+ orgs) → única org → onboarding (0 orgs). | MUST |
| AUTH-003.FR-09 | Logout revoga a sessão atual (`revoke_reason=logout`), limpa os cookies e responde 204; é idempotente e funciona mesmo com access expirado, desde que haja refresh cookie ou access válido. | MUST |
| AUTH-003.FR-10 | `GET /me` retorna id, nome, e-mail, métodos de login (senha/Google), `lastActiveOrganizationId`. | MUST |
| AUTH-003.FR-11 | A SPA, no boot, chama `/csrf` e `/me`; 401 → tenta refresh uma vez → falhou → estado anônimo. | MUST |
| AUTH-003.FR-12 | Logout em uma aba propaga para as demais abas (BroadcastChannel) e limpa o cache do TanStack Query. | SHOULD |

## 5. Regras de negócio
- `returnUrl` aceito somente se for caminho relativo da SPA (começa com `/`, não `//`, sem esquema). Caso contrário, é ignorado.
- `lastActiveOrganizationId` é atualizado em TEN-003; não é prova de acesso.

## 6. NFR relevantes
NFR-SEC-03, NFR-SEC-04, NFR-SEC-07, NFR-SEC-11, NFR-A11Y-01–03.

## 7. Fluxos
```mermaid
sequenceDiagram
    participant S as SPA
    participant A as API
    participant D as DB
    S->>A: POST /auth/login {email, password} + X-XSRF-TOKEN
    A->>A: rate limit (IP, IP+e-mail)
    A->>D: busca usuário por email_normalized
    alt inexistente
        A->>A: verifica hash fictício
        A-->>S: 401 auth.invalid_credentials
    else bloqueado (lockout_end > now)
        A->>A: verifica hash (tempo uniforme)
        A-->>S: 401 auth.invalid_credentials
    else senha errada
        A->>D: incrementa falhas (pode bloquear)
        A-->>S: 401 auth.invalid_credentials
    else senha certa e não verificado
        A-->>S: 403 auth.email_not_verified
    else sucesso
        A->>D: zera falhas, cria sessão + refresh, auditoria user.logged_in
        A-->>S: 200 {user, organizations} + Set-Cookie
    end
```

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Body inválido | 400 | `validation.failed` |
| Sem CSRF | 400 | `csrf.invalid` |
| Credenciais inválidas / bloqueado / só Google | 401 | `auth.invalid_credentials` |
| Não verificado | 403 | `auth.email_not_verified` |
| Rate limit | 429 | `rate_limited` |
| `/me` sem sessão | 401 | `auth.unauthenticated` ou `auth.token_expired` |
| Logout sem nenhum cookie | 204 | — (idempotente) |

## 9. Critérios de aceite
- **AUTH-003.AC-01** — Dado usuário verificado e senha correta, quando faço login, então recebo 200 com `user` e `organizations`, cookies `__Host-nx_at` (`HttpOnly; Secure; SameSite=Strict; Path=/`) e `__Secure-nx_rt` (`HttpOnly; Secure; SameSite=Strict; Path=/api/v1/auth`), e existe uma sessão `Active`.
- **AUTH-003.AC-02** — Dados e-mail inexistente, senha errada e conta bloqueada, quando faço login, então as três respostas têm status e corpo idênticos (exceto `traceId`).
- **AUTH-003.AC-03** — Dado usuário pendente com senha correta, então recebo 403 `auth.email_not_verified` e nenhum cookie de sessão; com senha errada recebo 401 (não revela pendência).
- **AUTH-003.AC-04** — Dado login sem `X-XSRF-TOKEN`, então recebo 400 `csrf.invalid` e nenhuma sessão é criada.
- **AUTH-003.AC-05** — Dada sessão ativa, quando faço logout, então recebo 204, os cookies voltam expirados, a sessão fica `Revoked(logout)` e o access token antigo é rejeitado em requests seguintes (≤ 30 s, D-010; no teste o cache é desabilitado ou o relógio avançado).
- **AUTH-003.AC-06** — Dado logout repetido ou sem cookies, então recebo 204.
- **AUTH-003.AC-07** — Dado `returnUrl=https://malicioso.com` ou `//malicioso.com`, quando faço login pela SPA, então sou levado ao destino padrão.
- **AUTH-003.AC-08** — Dado usuário com 0 orgs, então o destino é o onboarding; com 1 org, a org; com 2+, a última ativa ou o seletor.
- **AUTH-003.AC-09** — Dado login bem-sucedido, então nenhum valor de token aparece em `localStorage`, `sessionStorage`, `document.cookie` ou no corpo da resposta (E2E).
- **AUTH-003.AC-10** — Dado um hash de senha com menos iterações que o configurado, quando faço login correto, então o hash é atualizado.
- **AUTH-003.AC-11** — Dadas duas abas abertas, quando saio em uma, então a outra vai para a tela de login sem exibir dados da org (E2E).

## 10. Contratos
```
POST /api/v1/auth/login
{ "email": "ana@exemplo.com", "password": "…" }
200 {
  "user": { "id": "…", "displayName": "Ana Souza", "email": "ana@exemplo.com" },
  "organizations": [ { "id": "…", "slug": "acme", "name": "Acme", "role": "Owner" } ],
  "lastActiveOrganizationId": "…"
}

POST /api/v1/auth/logout → 204
GET  /api/v1/auth/me → 200 { "id", "displayName", "email", "loginMethods": ["password","google"], "lastActiveOrganizationId" }
```

## 11. Impacto no modelo de dados
`identity.sessions`, `identity.refresh_tokens` (AUTH-006); `users.failed_login_count`, `users.lockout_end`; `users.last_active_organization_id` (TEN-003).

## 12. Autorização e segurança
- Login CSRF mitigado por antiforgery obrigatório.
- Session fixation: sempre nova sessão e novos tokens no login; nenhum identificador anterior é reaproveitado.
- Auditoria: `user.logged_in` (método, device label, IP), `user.logged_out`.
- Mensagens de erro em pt-BR, genéricas.

## 13. Testes
| Caso | Tipo | Cobre |
|---|---|---|
| Validação de `returnUrl` | Unit (TS) | AC-07 |
| Árvore de decisão de destino | Unit (TS) | AC-08 |
| Login: sucesso, atributos de cookie | Integração API | AC-01 |
| Uniformidade de falhas | Integração API | AC-02, AC-03 |
| CSRF obrigatório | Integração API | AC-04 |
| Logout + rejeição do access | Integração API | AC-05, AC-06 |
| Re-hash | Integração | AC-10 |
| Formulário de login (erros, loading, a11y) | Componente | NFR-A11Y |
| Storage limpo; logout multi-aba | E2E | AC-09, AC-11 |

## 14. Dependências e riscos
Risco: a lógica de destino espalhada entre API e SPA → a API só fornece dados; a decisão é da SPA, coberta por testes unitários.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B |
