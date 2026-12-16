# AUTH-006 — Sessões, access token e refresh com rotação

| Campo | Valor |
|---|---|
| ID | AUTH-006 |
| Status | Em revisão |
| Release / Milestone | R1 / M2 |
| Dependências | AUTH-003 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Manter o usuário autenticado com access tokens de curta duração e refresh tokens rotacionados a cada uso, detectando reutilização (indício de roubo) e permitindo revogação rápida.

## 2. Contexto e escopo
- **Dentro:** ciclo de vida da sessão, emissão/validação do access token, endpoint de refresh, rotação, detecção de reuso, janela de tolerância para corridas legítimas, expiração (inatividade/absoluta), limite de sessões, coordenação entre abas na SPA, limpeza.
- **Fora:** UI de dispositivos (AUTH-008), rate limit (AUTH-007).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| SPA em nome do usuário | Possui `__Secure-nx_rt` válido |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUTH-006.FR-01 | Login (senha ou Google) cria uma **sessão** com `idle_expires_at = now + 14 d` e `absolute_expires_at = now + 30 d`, e o primeiro refresh token da família. | MUST |
| AUTH-006.FR-02 | Access token conforme README §2.2 (10 min). Requests autenticados exigem assinatura válida, `exp` futuro **e** sessão `sid` ativa (consulta com cache de até 30 s). | MUST |
| AUTH-006.FR-03 | `POST /auth/refresh`: localiza o token pelo hash. Se válido (não usado, sessão ativa, não expirada), marca-o como usado **de forma condicional** (`used_at IS NULL`), cria o sucessor (`replaced_by_id`), estende `idle_expires_at` (limitado por `absolute_expires_at`), atualiza `last_seen_at`/`last_ip` e emite novos cookies. | MUST |
| AUTH-006.FR-04 | **Detecção de reuso:** token já usado apresentado **fora** da janela de tolerância → revogar a sessão (`revoke_reason=refresh_reuse`), limpar cookies, responder `401 auth.session_invalid`, gravar auditoria `user.refresh_reuse_detected`, incrementar a métrica e enfileirar e-mail de alerta ao usuário. | MUST |
| AUTH-006.FR-05 | **Janela de tolerância (10 s, configurável):** token usado há ≤ 10 s, cujo sucessor ainda não foi usado, → `409 auth.refresh_superseded` **sem** emitir tokens e **sem** revogar. O cliente repete o request original (o navegador já tem o cookie novo). | MUST |
| AUTH-006.FR-06 | Token desconhecido, de sessão revogada/expirada → `401 auth.session_invalid` e cookies limpos. | MUST |
| AUTH-006.FR-07 | Máximo de **20 sessões ativas** por usuário; ao criar a 21ª, revogar a de `last_seen_at` mais antigo (`revoke_reason=session_limit`). | MUST |
| AUTH-006.FR-08 | Revogação de sessão (qualquer motivo) torna o access token correspondente inválido em ≤ 30 s (D-010) e o refresh imediatamente. | MUST |
| AUTH-006.FR-09 | Mudança de `security_stamp` (reset de senha etc.) revoga as sessões conforme a spec de origem. | MUST |
| AUTH-006.FR-10 | **SPA:** interceptor do cliente HTTP: em `401 auth.token_expired`, executa **um** refresh compartilhado (single-flight na aba + Web Locks API entre abas), depois repete o request; em `409 auth.refresh_superseded`, repete o request; em `auth.session_invalid`, limpa o cache e vai ao login preservando `returnUrl`. | MUST |
| AUTH-006.FR-11 | Refresh proativo opcional antes da expiração quando a aba está visível. | COULD |
| AUTH-006.FR-12 | Job de limpeza: apagar refresh tokens usados/expirados há mais de 30 dias; anonimizar IP/UA de sessões encerradas há mais de 90 dias (NFR-PRIV-02). | MUST |

## 5. Regras de negócio
- A família de tokens = a sessão. Revogar a sessão invalida todos os tokens da família.
- A janela de tolerância nunca emite tokens: quem perde a corrida não ganha credenciais novas; por isso um atacante que reutiliza um token dentro da janela não obtém acesso.

## 6. NFR relevantes
NFR-SEC-03, NFR-SEC-06, NFR-SEC-11, NFR-CON-02 (rotação sob concorrência), NFR-OBS-03 (métrica de reuso).

## 7. Fluxos

### 7.1 Rotação normal e reuso
```mermaid
sequenceDiagram
    participant U as Usuário legítimo
    participant X as Atacante (copiou RT1)
    participant A as API
    U->>A: refresh com RT1
    A-->>U: RT2 (RT1 usado em t0)
    Note over X,A: t0 + 5 min
    X->>A: refresh com RT1
    A->>A: RT1 usado há > 10 s → REUSO
    A-->>X: 401 auth.session_invalid
    A->>A: revoga sessão (RT2 também morre)
    U->>A: refresh com RT2
    A-->>U: 401 auth.session_invalid → login
```

### 7.2 Corrida legítima entre abas (sem Web Locks disponível)
Duas requisições levam RT1 ao mesmo tempo → uma vence (RT2); a outra encontra RT1 usado há < 10 s com RT2 ainda não usado → `409 auth.refresh_superseded` → repete o request original com o cookie RT2 já gravado pelo navegador.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Sem cookie de refresh | 401 | `auth.session_invalid` |
| Token desconhecido | 401 | `auth.session_invalid` |
| Reuso fora da janela | 401 | `auth.session_invalid` (+ revogação) |
| Reuso dentro da janela | 409 | `auth.refresh_superseded` |
| Sessão expirada (idle/absoluta) | 401 | `auth.session_invalid` |
| Access expirado em request comum | 401 | `auth.token_expired` |
| Access com assinatura inválida / `kid` desconhecido | 401 | `auth.unauthenticated` |
| Sem CSRF no refresh | 400 | `csrf.invalid` |

## 9. Critérios de aceite
- **AUTH-006.AC-01** — Dado access expirado (relógio +11 min), quando chamo um endpoint autenticado, então recebo `401 auth.token_expired`; após refresh, o mesmo request retorna 200.
- **AUTH-006.AC-02** — Dado RT1 válido, quando faço refresh, então recebo novos cookies, RT1 fica `used_at` preenchido com `replaced_by_id` = RT2, e RT2 funciona.
- **AUTH-006.AC-03** — Dado RT1 usado há 11 s, quando ele é reapresentado, então recebo 401 `auth.session_invalid`, a sessão fica `Revoked(refresh_reuse)`, RT2 deixa de funcionar, o access da sessão é rejeitado (≤ 30 s), há auditoria e e-mail de alerta na outbox.
- **AUTH-006.AC-04** — Dado RT1 usado há 3 s com RT2 não usado, quando reapresentado, então recebo 409 `auth.refresh_superseded`, nenhum cookie é emitido e a sessão continua ativa.
- **AUTH-006.AC-05** — Dadas 10 requisições paralelas de refresh com o mesmo RT1, então exatamente uma emite tokens, as demais recebem 409, e a sessão continua ativa.
- **AUTH-006.AC-06** — Dada sessão sem atividade por 14 d + 1 min, então o refresh falha com `auth.session_invalid`; dada sessão com refreshes diários, então ela expira aos 30 dias mesmo ativa.
- **AUTH-006.AC-07** — Dado usuário com 20 sessões ativas, quando faz o 21º login, então a sessão menos recentemente usada é revogada com `session_limit`.
- **AUTH-006.AC-08** — Dado JWT com assinatura adulterada, `alg=none` ou `kid` desconhecido, então recebo `401 auth.unauthenticated`.
- **AUTH-006.AC-09** — Dado access token válido de sessão revogada, quando o cache de 30 s expira, então requests são rejeitados com `auth.session_invalid`.
- **AUTH-006.AC-10** — Os cookies emitidos no refresh mantêm os atributos de README §2.1, e o refresh cookie não é enviado a rotas fora de `/api/v1/auth` (E2E inspecionando requests).
- **AUTH-006.AC-11** — SPA: com duas abas e access expirado, uma única chamada de refresh é feita (Web Locks) e ambas as abas continuam funcionando (E2E).
- **AUTH-006.AC-12** — Job de limpeza remove tokens antigos e anonimiza sessões encerradas há mais de 90 dias, sem tocar sessões ativas.

## 10. Contratos
`POST /api/v1/auth/refresh` (sem body; cookie + `X-XSRF-TOKEN`) → `204` + Set-Cookie | `401 auth.session_invalid` | `409 auth.refresh_superseded`.

## 11. Impacto no modelo de dados
`identity.sessions`, `identity.refresh_tokens` (README §5). Índices: único em `refresh_tokens.token_hash`; `sessions (user_id) WHERE revoked_at IS NULL`; `refresh_tokens (session_id)`.

## 12. Autorização e segurança
- Ameaças: roubo de refresh token (rotação + reuso), roubo de access token (vida curta + HttpOnly + revogação ≤ 30 s), XSS (HttpOnly impede leitura; CSP reduz a superfície), CSRF (SameSite + antiforgery), replay concorrente (atualização condicional).
- Chaves de assinatura: `kid` no header; suporte a duas chaves válidas durante a rotação.
- Auditoria: `user.refresh_reuse_detected`, `user.session_revoked` (com motivo). Refresh normal **não** é auditado (volume); só gera métrica.

## 13. Testes
| Caso | Tipo | Cobre |
|---|---|---|
| Cálculo de expiração idle/absoluta | Unit | FR-01, FR-03 |
| Classificação de refresh (válido / tolerância / reuso / desconhecido) como função pura | Unit | FR-03–06 |
| Fluxos de refresh e reuso com `TimeProvider` falso | Integração | AC-01–04, AC-06 |
| Concorrência de refresh | Integração (paralelo) | AC-05 |
| Limite de sessões | Integração | AC-07 |
| JWT adulterado | Integração | AC-08 |
| Revogação + cache | Integração | AC-09 |
| Interceptor da SPA (single-flight, 409, 401) | Unit/Integração TS com MSW | FR-10 |
| Multi-aba e escopo do cookie | E2E | AC-10, AC-11 |
| Job de limpeza | Integração | AC-12 |

## 14. Dependências e riscos
- R-03 do Discovery (falsos positivos) é mitigado por FR-05 + FR-10; a métrica de reuso deve ser observada no uso real.
- O cache de 30 s fica em memória (instância única, local). Com múltiplas instâncias seria necessário Redis ou consulta direta (registrado para o futuro).

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B |
