# AUTH-002 — Verificação de e-mail

| Campo | Valor |
|---|---|
| ID | AUTH-002 |
| Status | Em revisão |
| Release / Milestone | R1 / M1 |
| Dependências | AUTH-001, AUTH-007 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Comprovar que a pessoa controla o e-mail informado antes de liberar o login (D-008) e operações que dependem do e-mail (convites).

## 2. Contexto e escopo
- **Dentro:** emissão de token, link no e-mail, confirmação, reenvio.
- **Fora:** reverificação por troca de e-mail (R2).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Visitante com conta pendente | Possui o link recebido por e-mail |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUTH-002.FR-01 | Token de verificação: 256 bits aleatórios, hash SHA-256 no banco, validade de 24 h, uso único. | MUST |
| AUTH-002.FR-02 | Emitir um novo token invalida todos os tokens de verificação anteriores do usuário. | MUST |
| AUTH-002.FR-03 | O link aponta para a SPA (`/verify-email#token=…`); a SPA envia o token por `POST`. Um `GET` nunca consome o token, para não ser gasto por scanners de links de e-mail. O token vai no fragmento para não chegar a logs de servidor ou proxies. | MUST |
| AUTH-002.FR-04 | Confirmação válida: marca `email_verified`, status `Active`, consome o token, grava `user.email_verified`. **Não** cria sessão. | MUST |
| AUTH-002.FR-05 | Após confirmar, a SPA mostra sucesso e leva ao login; se havia convite pendente no contexto, preserva-o (MEM-002). | MUST |
| AUTH-002.FR-06 | Reenvio por e-mail informado: sempre `202` com corpo único; só envia se existir conta `PendingVerification`. | MUST |
| AUTH-002.FR-07 | Reenvio limitado a 1 por minuto e 5 por dia por conta, além dos limites por IP (AUTH-007). Excesso continua respondendo 202 (sem revelar), sem enviar. | MUST |
| AUTH-002.FR-08 | Token de conta já verificada → resposta de sucesso idempotente ("seu e-mail já está verificado"), sem revelar mais nada. | SHOULD |

## 5. Regras de negócio
- Verificação via token também é concedida implicitamente por: reset de senha concluído (AUTH-004.FR-07) e login Google com `email_verified=true` do mesmo e-mail (AUTH-005).

## 6. NFR relevantes
NFR-SEC-06, NFR-SEC-07, NFR-OBS-04 (token nunca em log; o fragmento `#` não chega ao servidor).

## 7. Fluxos
1. Usuário abre o link → SPA lê o token do fragmento e remove-o da URL (`history.replaceState`).
2. SPA chama `POST /api/v1/auth/email/verify { token }`.
3. API calcula o hash, encontra o token `EmailVerification` não consumido e não expirado, e confirma numa transação.
4. 200 → tela de sucesso.

Alternativo — token inválido/expirado/usado: tela de erro com formulário de reenvio.

## 8. Cenários de erro e limites
| Situação | HTTP | Código | Comportamento |
|---|---|---|---|
| Token inexistente, expirado, consumido ou de outro propósito (ex.: reset) | 400 | `auth.token_invalid` | Mensagem única; oferece reenvio |
| Duas confirmações simultâneas do mesmo token | 200 + 400 | — | Consumo condicional (`consumed_at IS NULL`); exatamente uma vence |
| Reenvio para e-mail inexistente/ativo | 202 | — | Nada enviado |

## 9. Critérios de aceite
- **AUTH-002.AC-01** — Dado um token válido, quando confirmo, então recebo 200, o usuário fica `Active` com `email_verified=true`, o token fica consumido e nenhum cookie de sessão é emitido.
- **AUTH-002.AC-02** — Dado um token emitido há 24 h + 1 s, quando confirmo, então recebo 400 `auth.token_invalid` e o usuário continua pendente.
- **AUTH-002.AC-03** — Dado um token já consumido, quando confirmo de novo, então recebo `auth.token_invalid` (ou o sucesso idempotente de FR-08 se a conta já está ativa — sem efeito colateral).
- **AUTH-002.AC-04** — Dado que solicitei reenvio, quando uso o token **antigo**, então recebo `auth.token_invalid`, e o novo funciona.
- **AUTH-002.AC-05** — Dado um token de reset de senha, quando o envio para verificação, então recebo `auth.token_invalid`.
- **AUTH-002.AC-06** — Dados reenvios para e-mail inexistente, ativo e pendente, então as três respostas são 202 idênticas e só o pendente gera mensagem na outbox.
- **AUTH-002.AC-07** — Dado um 2º reenvio em menos de 60 s para a mesma conta, então a resposta é 202 e nenhuma mensagem nova é enfileirada.
- **AUTH-002.AC-08** — Dado que abro o link, quando a página carrega, então o token não permanece na barra de endereços e nenhum request `GET` contém o token.
- **AUTH-002.AC-09** — Dadas duas confirmações paralelas do mesmo token, então exatamente uma retorna sucesso de primeira confirmação e um único evento `user.email_verified` é gravado.

## 10. Contratos
- `POST /api/v1/auth/email/verify` `{ "token": "<base64url>" }` → `200 { "status": "verified" }` | `400 auth.token_invalid`.
- `POST /api/v1/auth/email/resend` `{ "email": "…" }` → `202 { "status": "accepted", "message": "…" }`.

## 11. Impacto no modelo de dados
`identity.user_tokens` (propósito `EmailVerification`), índice único em `token_hash`, índice `(user_id, purpose) WHERE consumed_at IS NULL`.

## 12. Autorização e segurança
Anônimo + CSRF + rate limit. Ameaças: força bruta de token (256 bits torna inviável; rate limit ainda aplicado), vazamento por `Referer`/logs (fragmento + `Referrer-Policy`), consumo por scanners (POST explícito).

## 13. Testes
| Caso | Tipo | Cobre |
|---|---|---|
| Geração/hash/comparação de token | Unit | FR-01 |
| Confirmar válido/expirado/usado/propósito errado | Integração | AC-01–05 |
| Reenvio uniforme e limitado | Integração | AC-06, AC-07 |
| Concorrência de confirmação | Integração | AC-09 |
| Página de verificação limpa a URL e usa POST | Componente + E2E | AC-08 |
| Cadastro → link do Mailpit → verificado → login | E2E | Fluxo completo |

## 14. Dependências e riscos
Templates de e-mail em pt-BR (Notifications). Risco: provedores de e-mail com "link preview" que executam JS — mitigado porque a confirmação exige POST disparado pela página (aceito: um preview que executa JS confirmaria o e-mail, o que só beneficia o dono legítimo do link).

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B |
