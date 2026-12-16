# AUTH-005 — Login com Google (OpenID Connect)

| Campo | Valor |
|---|---|
| ID | AUTH-005 |
| Status | Em revisão |
| Release / Milestone | R1 / M9 |
| Dependências | AUTH-003, AUTH-006 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir cadastro e login com conta Google usando o handler OpenID Connect oficial do ASP.NET Core, com regras de vinculação que impedem sequestro de conta.

## 2. Contexto e escopo
- **Dentro:** início do fluxo, callback, criação/vinculação de conta, desvinculação, feature flag, IdP fake para testes.
- **Fora:** outros provedores (estrutura permite adicionar), SSO por organização (futuro).
- **Ambiente local:** o Google aceita redirect `https://localhost:<porta>`. As credenciais (client id/secret) são criadas pelo dono do projeto e ficam em user-secrets. Sem credenciais, o recurso fica desligado (P-07 do Discovery).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Visitante | Conta Google; aceitou os termos na tela de entrada (texto junto ao botão) |
| Usuário autenticado | Para vincular/desvincular em Perfil → Segurança |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUTH-005.FR-01 | Usar `AddOpenIdConnect` com authority `https://accounts.google.com` (discovery), Authorization Code + PKCE, escopos `openid email profile`, validação de `state` e `nonce` pelo handler. **Nenhuma implementação própria de OAuth.** | MUST |
| AUTH-005.FR-02 | `GET /external/google/start?returnUrl=&intent=login|link|reauth&termsVersion=` (`reauth`: ver AUTH-010.FR-03) dispara o challenge; `returnUrl` validado (regra de AUTH-003). | MUST |
| AUTH-005.FR-03 | Exigir `email_verified=true` no ID token; caso contrário, falhar com `auth.external_login_failed` (motivo `email_not_verified`). | MUST |
| AUTH-005.FR-04 | Resolução de conta, nesta ordem: (a) vínculo existente `(google, sub)` → login; (b) usuário `Active` verificado com o mesmo e-mail normalizado → vincular automaticamente + e-mail de aviso + auditoria → login; (c) usuário `PendingVerification` com o mesmo e-mail → **descartar a senha pendente**, marcar verificado/`Active`, vincular → login (mitigação de pré-sequestro); (d) nenhum → criar usuário `Active` verificado sem senha, com nome do perfil e aceite de termos do `start` → login. | MUST |
| AUTH-005.FR-05 | `intent=link` (usuário autenticado): vincula o `sub` à conta atual mesmo com e-mail diferente; se o `sub` já pertence a outra conta → erro `external_already_linked`. | MUST |
| AUTH-005.FR-06 | Após o callback, criar sessão (AUTH-006) com `auth_method=google`, emitir cookies e redirecionar (302) para a SPA no destino calculado. Erros redirecionam para `/login?error=<motivo>`. | MUST |
| AUTH-005.FR-07 | Desvincular (`DELETE /external/google`) exige reautenticação recente (AUTH-010) e só é permitido se a conta tiver senha; senão `409 auth.external_unlink_forbidden`. | MUST |
| AUTH-005.FR-08 | Não armazenar tokens do Google (access/refresh/id token) após o callback; só `sub` e o e-mail no momento do vínculo. | MUST |
| AUTH-005.FR-09 | Feature flag `Authentication:Google:Enabled`; desligada → botão oculto e endpoints `404`. | MUST |
| AUTH-005.FR-10 | O cookie temporário do handler externo (correlação) usa `SameSite=None; Secure` apenas durante o fluxo, com vida curta (≤ 10 min), e é descartado no callback. | MUST |

## 5. Regras de negócio
- O e-mail do Google não substitui o e-mail da conta em vínculos existentes (mudança de e-mail no Google não altera a conta Nexora).
- A vinculação automática (FR-04b) só ocorre porque **os dois lados** têm e-mail verificado; é registrada e notificada.

## 6. NFR relevantes
NFR-SEC-03, NFR-SEC-06, NFR-ENV-03 (sem Google real nos testes).

## 7. Fluxos
```mermaid
sequenceDiagram
    participant S as SPA
    participant A as API (handler OIDC)
    participant G as Google
    S->>A: navega GET /auth/external/google/start?returnUrl=/o/acme
    A-->>S: 302 para Google (state, nonce, PKCE) + cookie de correlação
    S->>G: autentica e consente
    G-->>A: 302 /auth/external/google/callback?code&state
    A->>G: troca code + code_verifier por tokens
    A->>A: valida id_token (assinatura, aud, iss, nonce, email_verified)
    A-->>S: 302 /auth/external/google/complete (cookie External)
    S->>A: GET /auth/external/google/complete
    A->>A: resolve conta (FR-04), cria sessão, SignOut(External)
    A-->>S: 302 /o/acme + Set-Cookie sessão
```

## 8. Cenários de erro e limites
| Situação | Resultado |
|---|---|
| Usuário cancela no Google | `/login?error=cancelled` |
| `state`/`nonce` inválido, cookie de correlação ausente | `/login?error=external_failed` |
| `email_verified=false` | `/login?error=email_not_verified` |
| `sub` já vinculado a outra conta (intent=link) | `/settings/security?error=external_already_linked` |
| Desvincular sem senha | `409 auth.external_unlink_forbidden` |
| Flag desligada | `404` |
| Conta `Deleted` com o mesmo e-mail | Tratada como inexistente (o e-mail foi anonimizado em PRIV-003) |

## 9. Critérios de aceite
(Executados contra um **IdP OIDC fake** local que emite ID tokens assinados com claims controladas.)
- **AUTH-005.AC-01** — Dado `sub` novo e e-mail inexistente, quando concluo o fluxo, então é criado um usuário `Active`, verificado, sem senha, com vínculo `(google, sub)`, a sessão tem `auth_method=google` e sou redirecionado ao onboarding.
- **AUTH-005.AC-02** — Dado usuário ativo com o mesmo e-mail, quando concluo o fluxo, então o vínculo é criado na conta existente, há auditoria `user.external_login_linked` e e-mail de aviso na outbox.
- **AUTH-005.AC-03** — Dado usuário **pendente** com o mesmo e-mail e senha definida por terceiro, quando concluo o fluxo, então a senha pendente é descartada (login por senha falha) e a conta fica ativa e vinculada.
- **AUTH-005.AC-04** — Dado ID token com `email_verified=false`, então nenhuma conta é criada ou vinculada e sou redirecionado com `error=email_not_verified`.
- **AUTH-005.AC-05** — Dados `state` adulterado ou `nonce` divergente, então o login falha sem criar sessão.
- **AUTH-005.AC-06** — Dado `returnUrl` externo, então sou redirecionado ao destino padrão.
- **AUTH-005.AC-07** — Dada conta só-Google, quando desvinculo, então recebo 409; com senha definida, recebo 204 e o vínculo some.
- **AUTH-005.AC-08** — Após o fluxo, nenhum token do Google é persistido (inspeção do banco).
- **AUTH-005.AC-09** — Dada a flag desligada, então `start` retorna 404 e a UI não exibe o botão.
- **AUTH-005.AC-10** — Dado vínculo existente e e-mail do Google alterado, quando faço login, então entro na mesma conta e o e-mail da conta não muda.

## 10. Contratos
- `GET /api/v1/auth/external/google/start?returnUrl=/o/acme&intent=login&termsVersion=2026-12` → 302.
- `GET /api/v1/auth/external/google/callback` → 302 (gerido pelo handler; rota configurada em `CallbackPath`), que redireciona para:
- `GET /api/v1/auth/external/google/complete` → lê o principal temporário `External`, aplica FR-04/FR-05, cria a sessão, descarta o cookie `External` e responde 302 para a SPA (ADR-002).
- `DELETE /api/v1/auth/external/google` → 204 | 409.

## 11. Impacto no modelo de dados
`identity.user_external_logins` com índice único `(provider, provider_subject)`; `users.password_hash` anulável.

## 12. Autorização e segurança
Ameaças: pré-sequestro de conta (FR-04c), sequestro por vinculação com e-mail não verificado (FR-03), CSRF de login OAuth (`state` + correlação), open redirect (validação de `returnUrl`), mix-up (provedor único, `iss` validado). O client secret fica em user-secrets/variáveis de ambiente.

## 13. Testes
| Caso | Tipo | Cobre |
|---|---|---|
| Resolução de conta (a)–(d) como função pura | Unit | FR-04 |
| Fluxo completo contra IdP fake | Integração (WebApplicationFactory + IdP fake) | AC-01–08, AC-10 |
| Flag | Integração | AC-09 |
| Botão e tratamento de `?error=` | Componente | FR-06 |
| Teste manual documentado com Google real (fora do CI) | Manual | Smoke |

## 14. Dependências e riscos
- O IdP fake será escolhido na Fase C (ex.: servidor OIDC mínimo em processo para testes, ou container leve como `navikt/mock-oauth2-server`).
- Risco: o e-mail informativo de vínculo automático (FR-04b) pode assustar usuários → o texto explica e oferece desvincular.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B |
| 2026-12-15 | Endpoint `complete` e handler OIDC genérico | ADR-002 |
