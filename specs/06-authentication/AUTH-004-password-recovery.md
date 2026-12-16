# AUTH-004 — Recuperação e alteração de senha

| Campo | Valor |
|---|---|
| ID | AUTH-004 |
| Status | Em revisão |
| Release / Milestone | R1 / M1 |
| Dependências | AUTH-001, AUTH-006, AUTH-007 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que quem esqueceu a senha recupere o acesso, e que usuários autenticados troquem a senha, sem permitir enumeração ou sequestro de conta.

## 2. Contexto e escopo
- **Dentro:** "esqueci a senha", redefinição por token, troca autenticada, definição de senha para conta só-Google via recuperação.
- **Fora:** MFA (R2), perguntas de segurança (nunca).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Usuário anônimo | Acesso à caixa de e-mail |
| Usuário autenticado | Sessão ativa e senha atual (para troca) |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUTH-004.FR-01 | `forgot` responde sempre `202` com corpo único. | MUST |
| AUTH-004.FR-02 | Se existir conta `Active` ou `PendingVerification` com o e-mail, enfileira o e-mail de redefinição; caso contrário, não envia nada. | MUST |
| AUTH-004.FR-03 | Token de reset: 256 bits, hash SHA-256, validade de **30 min**, uso único; um novo pedido invalida os anteriores. | MUST |
| AUTH-004.FR-04 | Link para a SPA (`/reset-password#token=…`), consumido por POST (mesmas regras de AUTH-002.FR-03). | MUST |
| AUTH-004.FR-05 | `reset` valida o token e a nova senha (AUTH-001.BR-01), grava o novo hash, troca o `security_stamp`, consome o token e **revoga todas as sessões** (`revoke_reason=password_reset`). | MUST |
| AUTH-004.FR-06 | `reset` não cria sessão; a SPA leva ao login com mensagem de sucesso. | MUST |
| AUTH-004.FR-07 | Reset concluído em conta `PendingVerification` também verifica o e-mail (posse comprovada). | MUST |
| AUTH-004.FR-08 | Após reset ou troca, enfileira e-mail "sua senha foi alterada" com orientação caso não tenha sido o titular. | MUST |
| AUTH-004.FR-09 | `change` exige a senha atual e a nova; revoga todas as **outras** sessões e mantém a atual (rotacionando seus tokens). | MUST |
| AUTH-004.FR-10 | Conta sem senha (só Google) não usa `change`; usa `forgot`/`reset` para definir uma senha. | MUST |
| AUTH-004.FR-11 | Nova senha igual à atual é rejeitada (`auth.password_policy`). | SHOULD |

## 5. Regras de negócio
Política de senha de AUTH-001.BR-01. BR-10 (revogação de sessões).

## 6. NFR relevantes
NFR-SEC-06, NFR-SEC-07, NFR-SEC-11, NFR-OBS-04.

## 7. Fluxos
**Recuperação:** `/forgot-password` → `POST forgot` → 202 → e-mail → `/reset-password#token` → nova senha → `POST reset` → 204 → `/login?reset=ok`.

**Troca:** Perfil → Segurança → senha atual + nova → `POST change` → 204 → aviso "outras sessões foram encerradas".

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Token inválido/expirado/usado/propósito errado | 400 | `auth.token_invalid` |
| Nova senha fora da política | 400 | `auth.password_policy` |
| Senha atual errada (change) | 400 | `auth.current_password_invalid` (conta como falha para o lockout de AUTH-007) |
| Conta sem senha chamando change | 409 | `auth.password_not_set` |
| Rate limit | 429 | `rate_limited` |

## 9. Critérios de aceite
- **AUTH-004.AC-01** — Dados e-mail existente e inexistente, quando peço recuperação, então ambas as respostas são 202 idênticas e só o existente gera mensagem na outbox.
- **AUTH-004.AC-02** — Dado token válido e senha válida, quando redefino, então recebo 204, a senha antiga falha, a nova funciona e **todas** as sessões do usuário ficam `Revoked(password_reset)`.
- **AUTH-004.AC-03** — Dado token com 30 min + 1 s, então recebo `auth.token_invalid`.
- **AUTH-004.AC-04** — Dados dois pedidos de recuperação, quando uso o token do primeiro, então recebo `auth.token_invalid`.
- **AUTH-004.AC-05** — Dado um token já usado, quando reutilizo, então recebo `auth.token_invalid`.
- **AUTH-004.AC-06** — Dada conta pendente, quando redefino a senha com sucesso, então a conta fica `Active` e verificada.
- **AUTH-004.AC-07** — Dadas sessões A (atual) e B, quando troco a senha em A, então A continua válida com novos tokens e B é revogada.
- **AUTH-004.AC-08** — Dada senha atual errada em `change`, então recebo `auth.current_password_invalid` e o contador de falhas aumenta.
- **AUTH-004.AC-09** — Dado reset ou troca concluídos, então há na outbox o e-mail "senha alterada" e auditoria `user.password_reset`/`user.password_changed`, sem a senha nos metadados.
- **AUTH-004.AC-10** — Dada conta só-Google, quando faço reset, então passo a ter os métodos `password` e `google`.

## 10. Contratos
- `POST /api/v1/auth/password/forgot` `{ email }` → 202.
- `POST /api/v1/auth/password/reset` `{ token, newPassword }` → 204.
- `POST /api/v1/auth/password/change` `{ currentPassword, newPassword }` → 204.

## 11. Impacto no modelo de dados
`identity.user_tokens` (propósito `PasswordReset`).

## 12. Autorização e segurança
`forgot`/`reset` anônimos com CSRF e rate limit por IP e por e-mail de destino; `change` autenticado. Ameaças: enumeração, token interceptado (validade curta + uso único), sessão do atacante persistindo após reset (revogação total).

## 13. Testes
| Caso | Tipo | Cobre |
|---|---|---|
| Fluxos forgot/reset/change e revogações | Integração API | AC-01–08, AC-10 |
| E-mail e auditoria | Integração | AC-09 |
| Formulários (política, confirmação de senha, erros) | Componente | FR-04, AC-a11y |
| Esqueci → Mailpit → redefinir → login | E2E | Fluxo completo |

## 14. Dependências e riscos
Risco: usuário redefine a senha enquanto um atacante usa a sessão → mitigado pela revogação total + D-010.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B |
