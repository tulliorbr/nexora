# AUTH-001 — Cadastro com e-mail e senha

| Campo | Valor |
|---|---|
| ID | AUTH-001 |
| Status | Em revisão |
| Release / Milestone | R1 / M1 |
| Dependências | AUTH-002, AUTH-007, Notifications (outbox) |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir que um visitante crie uma conta com e-mail e senha sem revelar se o e-mail já está cadastrado.

## 2. Contexto e escopo
- **Dentro:** formulário de cadastro, política de senha, aceite de termos, criação da conta `PendingVerification`, disparo do e-mail de verificação, tratamento de e-mail já existente, expurgo de contas não verificadas.
- **Fora:** cadastro via Google (AUTH-005); verificação em si (AUTH-002); alteração de e-mail (R2, D-009); CAPTCHA (AUTH-007, opcional).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Visitante | Não autenticado (se autenticado, a SPA redireciona para a org ativa) |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUTH-001.FR-01 | Coletar nome de exibição, e-mail, senha e aceite dos termos (versão vigente). | MUST |
| AUTH-001.FR-02 | Validar no cliente (Zod) e no servidor com as mesmas regras; o servidor é a autoridade. | MUST |
| AUTH-001.FR-03 | E-mail novo → criar usuário `PendingVerification` e enfileirar o e-mail de verificação (AUTH-002) na mesma transação. | MUST |
| AUTH-001.FR-04 | E-mail de conta `Active` → não alterar a conta; enfileirar e-mail "tentativa de cadastro com seu e-mail" com links para login e recuperação de senha. | MUST |
| AUTH-001.FR-05 | E-mail de conta `PendingVerification` → **substituir** nome, senha e aceite pelos novos dados, invalidar tokens de verificação anteriores e enviar novo e-mail de verificação (mitiga pré-sequestro de conta). | MUST |
| AUTH-001.FR-06 | Responder sempre `202 Accepted` com o mesmo corpo nos três casos (FR-03, 04, 05). | MUST |
| AUTH-001.FR-07 | A SPA mostra a tela "Verifique seu e-mail" com opção de reenvio (AUTH-002) e **não** autentica o usuário. | MUST |
| AUTH-001.FR-08 | Contas `PendingVerification` com mais de 7 dias são expurgadas por job. | MUST |
| AUTH-001.FR-09 | Medidor de força da senha no cliente (informativo, não bloqueia além da política). | COULD |

## 5. Regras de negócio
- **AUTH-001.BR-01 — Política de senha:** 10 a 128 caracteres, qualquer caractere Unicode (inclusive espaços); **sem** regras de composição; rejeitar senhas da lista local de senhas comuns (top 100 mil, empacotada, sem chamada externa); rejeitar senha igual ao e-mail ou que o contenha.
- **AUTH-001.BR-02 — Nome de exibição:** 1 a 100 caracteres após trim; sem caracteres de controle.
- **AUTH-001.BR-03 — E-mail:** formato válido (validação pragmática, não RFC completa), ≤ 254 caracteres, normalizado conforme BR-14.
- **AUTH-001.BR-04 — Termos:** aceite obrigatório; gravar versão e data/hora do aceite.
- Aplica BR-14 (normalização de e-mail).

## 6. Requisitos não funcionais relevantes
NFR-SEC-05 (hash), NFR-SEC-06 (tokens), NFR-SEC-07 (respostas uniformes, inclusive em **tempo**: o hash da senha é calculado nos três casos e o envio de e-mail é sempre assíncrono via outbox), NFR-A11Y-01/03, NFR-PRIV-02 (expurgo).

## 7. Fluxos

### 7.1 Principal (e-mail novo)
1. Visitante abre `/signup`, preenche e envia.
2. SPA valida, chama `POST /api/v1/auth/signup` com `X-XSRF-TOKEN`.
3. API valida, aplica rate limit (AUTH-007), calcula o hash e cria o usuário + token de verificação + mensagem de outbox + evento `user.signed_up` numa transação.
4. API responde 202; SPA navega para `/signup/check-email`.
5. Worker envia o e-mail.

### 7.2 Alternativos
- **A1 — e-mail já ativo:** passo 3 não cria usuário; enfileira o e-mail informativo (FR-04). Resposta idêntica.
- **A2 — e-mail pendente:** passo 3 atualiza a conta pendente (FR-05). Resposta idêntica.
- **A3 — veio de convite:** a URL carrega `?invitation=<token>`; o e-mail vem pré-preenchido (editável) e, após verificação + login, a SPA retoma o aceite (MEM-002).

## 8. Cenários de erro e limites
| Situação | HTTP | Código | Comportamento |
|---|---|---|---|
| Campo inválido / termos não aceitos | 400 | `validation.failed` | `errors` por campo; nada é gravado |
| Senha fora da política | 400 | `auth.password_policy` | `errors.password` com o motivo (tamanho, comum, contém e-mail) |
| Sem CSRF | 400 | `csrf.invalid` | — |
| Rate limit | 429 | `rate_limited` | `Retry-After` |
| Corrida: dois cadastros simultâneos do mesmo e-mail novo | 202 | — | Constraint única em `email_normalized`; o perdedor é tratado como A2 (sem 500) |
| SMTP indisponível | 202 | — | Mensagem fica na outbox com retry (NFR-AVL-03) |

## 9. Critérios de aceite
- **AUTH-001.AC-01** — Dado um e-mail não cadastrado, quando envio dados válidos, então recebo 202, existe um usuário `PendingVerification` com senha em hash (nunca em texto) e há uma mensagem de verificação na outbox.
- **AUTH-001.AC-02** — Dado um e-mail de conta ativa, quando me cadastro com ele, então recebo 202 com corpo idêntico ao AC-01, a conta não muda (hash, nome e security stamp iguais) e é enfileirado o e-mail informativo.
- **AUTH-001.AC-03** — Dado um e-mail de conta pendente, quando me cadastro com nova senha, então a senha antiga deixa de funcionar após a verificação, o token de verificação anterior é invalidado e um novo é enviado.
- **AUTH-001.AC-04** — Dada uma senha com 9 caracteres, ou presente na lista de senhas comuns, ou contendo o e-mail, quando me cadastro, então recebo 400 `auth.password_policy` com o motivo.
- **AUTH-001.AC-05** — Dada uma senha de 10 caracteres só com letras minúsculas fora da lista comum, quando me cadastro, então ela é aceita (sem regra de composição).
- **AUTH-001.AC-06** — Dado o aceite de termos ausente, quando envio, então recebo 400 `validation.failed` com erro em `acceptTerms`.
- **AUTH-001.AC-07** — Dados 20 cadastros paralelos do mesmo e-mail novo, quando processados, então existe exatamente um usuário e todas as respostas são 202.
- **AUTH-001.AC-08** — Dado um usuário pendente criado há 7 dias + 1 minuto (relógio controlado), quando o job de expurgo roda, então o usuário e seus tokens são removidos; um pendente com 6 dias permanece.
- **AUTH-001.AC-09** — A diferença entre a mediana dos tempos de resposta para e-mail novo e para e-mail existente é menor que 50 ms em 30 amostras (teste de integração não bloqueante por flakiness, executado no CI com tolerância).
- **AUTH-001.AC-10** — O formulário de cadastro não tem violações axe *serious/critical*; erros são anunciados e o foco vai para o primeiro campo inválido.
- **AUTH-001.AC-11** — Após o cadastro, nenhum cookie de sessão é emitido.

## 10. Contratos
`POST /api/v1/auth/signup`
```json
// request
{ "displayName": "Ana Souza", "email": "ana@exemplo.com", "password": "…", "acceptTerms": true, "termsVersion": "2026-12" }
// 202
{ "status": "accepted", "message": "Se o e-mail puder ser usado, você receberá instruções em instantes." }
```
`termsVersion` diferente da vigente → 400 `validation.failed` (força recarregar os termos).

## 11. Impacto no modelo de dados
`identity.users` (colunas de §5 do README da área), `identity.user_tokens` (propósito `EmailVerification`), `infra.outbox_messages`. Índice único em `users.email_normalized`.

## 12. Autorização e segurança
- Endpoint anônimo, com CSRF e rate limit.
- Ameaças: enumeração (FR-06 + tempo uniforme), pré-sequestro de conta (FR-05 + AUTH-005 regra de vinculação), spam de e-mails para terceiros (rate limit por e-mail de destino em AUTH-007), senhas fracas (BR-01).
- Logs nunca contêm a senha; e-mail mascarado (`a***@exemplo.com`).
- Auditoria: `user.signed_up` apenas para conta criada (FR-03).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Validador de política de senha (tamanhos, lista comum, contém e-mail, Unicode) | Unit | BR-01, AC-04, AC-05 |
| Normalização de e-mail | Unit | BR-03, BR-14 |
| Cadastro novo / existente ativo / existente pendente | Integração (API + Postgres) | AC-01–03 |
| Cadastro paralelo | Integração (concorrência) | AC-07 |
| Job de expurgo com `TimeProvider` falso | Integração | AC-08 |
| Uniformidade de tempo | Integração (tolerante) | AC-09 |
| Formulário: validação, erros do servidor mapeados para campos, estado de envio | Componente (RTL + MSW) | FR-02, AC-06 |
| Acessibilidade do formulário | Componente (axe) + E2E | AC-10 |
| Cadastro → e-mail no Mailpit | E2E | Fluxo 7.1 |

## 14. Dependências e riscos
- Lista de senhas comuns: escolher uma fonte com licença compatível (ex.: SecLists, MIT) e documentar a origem.
- Risco: o teste de tempo é sensível ao ambiente → executado com tolerância e marcado como verificação estatística, nunca desabilitado em silêncio.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B |
