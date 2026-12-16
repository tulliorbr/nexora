# AUTH-010 — Reautenticação recente para operações sensíveis

| Campo | Valor |
|---|---|
| ID | AUTH-010 |
| Status | Em revisão |
| Release / Milestone | R1 / M2 (mecanismo); consumida em M4, M8 e M10 |
| Dependências | AUTH-003, AUTH-005, AUTH-006 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Exigir que o usuário prove novamente sua identidade antes de operações de alto impacto, limitando o dano de uma sessão sequestrada ou de um computador deixado desbloqueado.

## 2. Contexto e escopo
- **Dentro:** endpoint de reautenticação por senha, reautenticação via Google (`intent=reauth`), marcação da sessão, filtro reutilizável `RequireRecentAuthentication`.
- **Operações que exigem (R1):** exportação de dados (PRIV-002), exclusão de conta (PRIV-003), exclusão de organização (TEN-005), transferência de propriedade (MEM-004), checkout e cancelamento de assinatura (BIL-002), desvincular Google (AUTH-005.FR-07).
- **Fora:** MFA como fator de reautenticação (R2).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Usuário autenticado | Sessão ativa |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUTH-010.FR-01 | `POST /api/v1/auth/reauthenticate { password }` verifica a senha do usuário da sessão e grava `sessions.reauthenticated_at = now`. | MUST |
| AUTH-010.FR-02 | Senha errada → `400 auth.current_password_invalid` e conta como falha para o lockout (AUTH-007). | MUST |
| AUTH-010.FR-03 | Conta sem senha → reautenticação pelo Google: `GET /auth/external/google/start?intent=reauth&returnUrl=…` com `prompt=login` e `max_age=0`; no `complete`, exige que o `sub` seja o vinculado ao usuário da sessão atual e que `auth_time` seja recente; então grava `reauthenticated_at`. | MUST |
| AUTH-010.FR-04 | Endpoints sensíveis declaram `RequireRecentAuthentication(TimeSpan.FromMinutes(10))`; fora da janela → `403 auth.reauthentication_required`. | MUST |
| AUTH-010.FR-05 | A SPA trata `auth.reauthentication_required` abrindo o diálogo de reautenticação (senha ou Google, conforme `loginMethods`) e repetindo a operação em caso de sucesso. | MUST |
| AUTH-010.FR-06 | A reautenticação vale apenas para a **sessão** em que ocorreu. | MUST |

## 5. Regras de negócio
Janela padrão de 10 min, configurável por operação (mínimo 1, máximo 30).

## 6. NFR relevantes
NFR-SEC-04, NFR-SEC-07, NFR-A11Y-02 (diálogo modal acessível).

## 7. Fluxos
Operação sensível → `403 auth.reauthentication_required` → diálogo → `POST /auth/reauthenticate` → 204 → SPA repete a operação.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Senha errada | 400 | `auth.current_password_invalid` |
| Conta sem senha usando o endpoint de senha | 409 | `auth.password_not_set` |
| Google com `sub` diferente do vinculado | — | redireciona com `?error=reauth_mismatch` |
| Fora da janela | 403 | `auth.reauthentication_required` |
| Rate limit | 429 | `rate_limited` (política `auth-login-account`) |

## 9. Critérios de aceite
- **AUTH-010.AC-01** — Dada sessão sem reautenticação, quando chamo um endpoint sensível, então recebo `403 auth.reauthentication_required`.
- **AUTH-010.AC-02** — Dada reautenticação com senha correta, quando chamo o endpoint sensível em até 10 min, então ele é executado; com 10 min + 1 s, recebo 403 de novo.
- **AUTH-010.AC-03** — Dada reautenticação na sessão A, quando a sessão B chama o endpoint sensível, então recebe 403.
- **AUTH-010.AC-04** — Dada senha errada, então recebo `auth.current_password_invalid` e o contador de falhas aumenta.
- **AUTH-010.AC-05** — Dada conta só-Google, quando reautentico com o IdP fake usando o mesmo `sub`, então `reauthenticated_at` é gravado; com outro `sub`, não.
- **AUTH-010.AC-06** — A SPA abre o diálogo ao receber o 403, repete a operação após sucesso e devolve o foco ao acionador (componente).
- **AUTH-010.AC-07** — Teste de arquitetura: todo endpoint da lista de §2 tem o metadado `RequireRecentAuthentication`.

## 10. Contratos
`POST /api/v1/auth/reauthenticate { "password": "…" }` → `204` | `400` | `409` | `429`.

## 11. Impacto no modelo de dados
`identity.sessions.reauthenticated_at timestamptz null`.

## 12. Autorização e segurança
Auditoria `user.reauthenticated` (método). A janela curta reduz o valor de um sequestro de sessão; o `prompt=login`/`max_age=0` evita reaproveitar uma sessão Google antiga.

## 13. Testes
| Caso | Tipo | Cobre |
|---|---|---|
| Filtro de janela com relógio falso | Integração | AC-01–03 |
| Senha errada e lockout | Integração | AC-04 |
| Google reauth contra IdP fake | Integração | AC-05 |
| Diálogo de reautenticação | Componente | AC-06 |
| Metadado obrigatório | Arquitetura | AC-07 |

## 14. Dependências e riscos
Proposta originada em PRIV-002 durante a Fase B; consolidada aqui como dona do mecanismo.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Consolidação da reautenticação usada por PRIV-002, PRIV-003, TEN-005 |
