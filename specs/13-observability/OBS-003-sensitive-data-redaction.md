# OBS-003 — Redação de dados sensíveis

| Campo | Valor |
|---|---|
| ID | OBS-003 |
| Status | Em revisão |
| Release / Milestone | R1 / M0–M1 |
| Dependências | OBS-001, AUD-001, PRIV-001 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Garantir que senhas, tokens, segredos, cookies e dados pessoais desnecessários nunca cheguem a logs, traces, métricas ou mensagens de erro.

## 2. Contexto e escopo
- **Dentro:** política de classificação, mecanismos de redação centralizados (`Microsoft.Extensions.Compliance.Redaction` ou equivalente), filtros de headers, mascaramento de e-mail, testes de varredura.
- **Fora:** DLP em sistemas externos.

## 3. Atores
Toda a base de código (mecanismo transversal).

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| OBS-003.FR-01 | Classificação de dados: `Secret` (senhas, tokens, chaves, cookies, códigos de verificação, assinaturas) → **nunca** registrado; `Personal` (e-mail, nome, IP) → mascarado/omitido em logs; `Identifier` (UUIDs) → permitido. | MUST |
| OBS-003.FR-02 | Tipos com campos sensíveis (DTOs de login, cadastro, reset etc.) marcam os campos com atributos de classificação; o logger usa redatores: `Secret` → `[REDACTED]`, e-mail → `a***@dominio`. | MUST |
| OBS-003.FR-03 | Logging de requisições HTTP (se habilitado) **nunca** registra corpo; headers em allowlist (`User-Agent`, `Content-Type`, `Accept`, `traceparent`); `Authorization`, `Cookie`, `Set-Cookie`, `X-XSRF-TOKEN`, `Nexora-Dev-Signature` são proibidos. | MUST |
| OBS-003.FR-04 | Query strings registradas sem valores para chaves sensíveis (`token`, `code`, `state`, `password`); o callback OIDC é registrado apenas pelo template de rota. | MUST |
| OBS-003.FR-05 | Spans: atributos `http.url`/`url.full` sem query string; nenhum atributo com corpo de request/response; `db.statement` sem parâmetros (OBS-001.FR-01). | MUST |
| OBS-003.FR-06 | Mensagens de exceção de validação que ecoem o valor recebido são sanitizadas antes de ir para log/resposta quando o campo é `Secret`. | MUST |
| OBS-003.FR-07 | Teste de varredura ("canário"): a suíte de integração usa valores marcadores únicos (ex.: senha `CANARY-PWD-<guid>`, tokens gerados) e, ao final, verifica que nenhum marcador aparece no log em memória, nos spans exportados, nas métricas, na auditoria e nos corpos de erro. | MUST |
| OBS-003.FR-08 | Analisador/regra estática simples: proibir interpolação de string em chamadas `ILogger` (`CA2254` como erro) para forçar templates estruturados redigíveis. | MUST |

## 5. Regras de negócio
Mascaramento de e-mail: primeiro caractere + `***` + `@` + domínio completo; e-mails com local-part de 1 caractere → `*@dominio`.

## 6. NFR relevantes
NFR-OBS-04, NFR-SEC-09, NFR-PRIV-01.

## 7. Fluxos
Desenvolvedor loga `logger.LogInformation("Login falhou para {Email}", email)` → redator `Personal` mascara → saída `Login falhou para a***@exemplo.com`.

## 8. Cenários de erro e limites
| Situação | Comportamento |
|---|---|
| Campo `Secret` logado por engano | Redator substitui por `[REDACTED]`; teste canário falharia se escapasse |
| Exceção de biblioteca com valor sensível na mensagem | Capturada no handler global; mensagem não vai para a resposta; log passa pelo filtro de padrões (tokens base64url longos) |

## 9. Critérios de aceite
- **OBS-003.AC-01** — Teste canário: após executar cadastro, login, reset, refresh, convite, aceite e webhook com marcadores, nenhum marcador aparece em logs, spans, métricas, auditoria ou respostas de erro.
- **OBS-003.AC-02** — Logs de uma requisição com `Cookie` e `X-XSRF-TOKEN` não contêm esses headers.
- **OBS-003.AC-03** — Span da rota `/api/v1/auth/external/google/callback?code=…&state=…` não contém `code` nem `state`.
- **OBS-003.AC-04** — Função de mascaramento: `ana@exemplo.com` → `a***@exemplo.com`; `a@x.io` → `*@x.io`.
- **OBS-003.AC-05** — Build falha com interpolação de string em chamada de log (`CA2254` como erro).
- **OBS-003.AC-06** — Erro de validação de senha retorna `errors.password` com o motivo, nunca o valor enviado.

## 10. Contratos
Nenhum endpoint.

## 11. Impacto no modelo de dados
Nenhum.

## 12. Autorização e segurança
Mecanismo transversal de defesa; complementa AUD-001 (allowlist de metadados).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Mascaramento e redatores | Unit | AC-04 |
| Canário ponta a ponta | Integração | AC-01, AC-03, AC-06 |
| Headers | Integração | AC-02 |
| Analisador | Build/CI | AC-05 |

## 14. Dependências e riscos
Risco de falsa sensação de segurança se o canário não cobrir um fluxo novo → checklist de PR exige incluir fluxos sensíveis novos no canário.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
