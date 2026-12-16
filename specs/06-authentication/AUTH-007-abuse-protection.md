# AUTH-007 — Proteção contra brute force, credential stuffing e enumeração

| Campo | Valor |
|---|---|
| ID | AUTH-007 |
| Status | Em revisão |
| Release / Milestone | R1 / M1 (limites básicos), M2 (métricas e alertas) |
| Dependências | AUTH-001 a AUTH-006 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Tornar ataques automatizados contra autenticação caros e detectáveis, sem prejudicar usuários legítimos e sem revelar quais contas existem.

## 2. Contexto e escopo
- **Dentro:** rate limiting por política, lockout de conta, respostas uniformes, resolução do IP do cliente, métricas, CAPTCHA opcional.
- **Fora:** WAF/proteção de rede (infra futura), detecção por reputação de IP (futuro).

## 3. Atores
Atacante (anti-persona), usuários legítimos afetados por falsos positivos.

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| AUTH-007.FR-01 | Rate limiting com o middleware nativo do ASP.NET Core, políticas nomeadas e valores configuráveis (tabela §5). Excesso → `429 rate_limited` com `Retry-After`. | MUST |
| AUTH-007.FR-02 | Lockout por conta: 10 falhas consecutivas → bloqueio de 15 min; bloqueios seguintes dobram até 24 h; um login bem-sucedido ou um reset zera o contador. | MUST |
| AUTH-007.FR-03 | Durante o lockout, a resposta é idêntica à de credencial inválida (AUTH-003.FR-02); um e-mail avisa o titular no primeiro bloqueio de cada janela, com link de redefinição. | MUST |
| AUTH-007.FR-04 | Respostas uniformes (status, corpo, tempo aproximado) em: cadastro, login, esqueci a senha, reenvio de verificação. | MUST |
| AUTH-007.FR-05 | IP do cliente: `ForwardedHeaders` habilitado **somente** para proxies conhecidos configurados (em dev: o proxy do Vite/loopback); nunca confiar em `X-Forwarded-For` arbitrário. | MUST |
| AUTH-007.FR-06 | Métricas: `nexora.auth.login.attempts{result}`, `nexora.auth.lockouts`, `nexora.auth.rate_limited{policy}`, `nexora.auth.refresh.reuse`. | MUST |
| AUTH-007.FR-07 | CAPTCHA (Cloudflare Turnstile) atrás de feature flag, exigido no login após 3 falhas por IP+e-mail e no cadastro; **desligado** em dev/testes por padrão (adaptador fake nos testes). | COULD |
| AUTH-007.FR-08 | Lista local de senhas comuns aplicada em cadastro, reset e troca (AUTH-001.BR-01) — reduz a eficácia de stuffing com senhas populares. | MUST |

## 5. Políticas de rate limit (valores iniciais)

| Política | Chave | Limite | Endpoints |
|---|---|---|---|
| `auth-login-ip` | IP | 20 / min (sliding window) | login |
| `auth-login-account` | IP + e-mail normalizado | 5 / min | login |
| `auth-signup` | IP | 5 / hora | signup |
| `auth-email-target` | e-mail de destino | 3 / hora | signup (e-mail informativo), forgot, resend |
| `auth-email-ip` | IP | 10 / hora | forgot, resend |
| `auth-token-ip` | IP | 20 / min | email/verify, password/reset |
| `auth-refresh` | sessão (ou IP se ausente) | 30 / min | refresh |
| `api-authenticated` | usuário | 300 / min | demais endpoints autenticados |

`auth-email-target` excedido **não** retorna 429 (revelaria existência): mantém o 202 uniforme e apenas não envia o e-mail.

Implementação em memória (instância única, D-003). Com múltiplas instâncias, mover para Redis (caso de uso justificado registrado).

## 6. NFR relevantes
NFR-SEC-07, NFR-OBS-03, NFR-OBS-04, NFR-ENV-04 (limites com relógio controlável nos testes).

## 7. Fluxos
Brute force numa conta → `auth-login-account` limita a 5/min → após 10 falhas a conta bloqueia 15 min → titular recebe e-mail → atacante continua recebendo 401 genérico.

Credential stuffing (muitas contas, um IP) → `auth-login-ip` limita a 20/min → métrica `rate_limited{policy=auth-login-ip}` sobe.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Política excedida (exceto e-mail destino) | 429 | `rate_limited` + `Retry-After` |
| Conta bloqueada | 401 | `auth.invalid_credentials` |
| CAPTCHA exigido e ausente/inválido (flag ligada) | 400 | `auth.captcha_required` |

## 9. Critérios de aceite
- **AUTH-007.AC-01** — Dado o 6º login em 1 min para o mesmo IP+e-mail, então recebo 429 com `Retry-After`.
- **AUTH-007.AC-02** — Dado o 21º login em 1 min do mesmo IP com e-mails diferentes, então recebo 429.
- **AUTH-007.AC-03** — Dadas 10 falhas consecutivas (limites de taxa relaxados no teste), então a conta fica bloqueada por 15 min; com a senha correta durante o bloqueio, recebo 401 genérico; após 15 min + 1 s, o login correto funciona.
- **AUTH-007.AC-04** — Dado o segundo bloqueio consecutivo, então a duração é 30 min (progressão), limitada a 24 h.
- **AUTH-007.AC-05** — Dado o primeiro bloqueio, então há um e-mail de aviso na outbox; um segundo bloqueio na mesma janela não gera novo e-mail.
- **AUTH-007.AC-06** — Dado o 4º pedido de recuperação em 1 h para o mesmo e-mail, então a resposta é 202 idêntica e nenhuma mensagem nova é enfileirada.
- **AUTH-007.AC-07** — Dado request com `X-Forwarded-For: 1.2.3.4` vindo de proxy não confiável, então o IP usado nos limites e na sessão é o da conexão.
- **AUTH-007.AC-08** — Após uma bateria de falhas, as métricas de FR-06 refletem as contagens (exportador em memória).
- **AUTH-007.AC-09** — Nenhum log da bateria contém senhas; e-mails aparecem mascarados.

## 10. Contratos
Erro `429`:
```json
{ "type": "https://nexora.local/problems/rate-limited", "title": "Muitas tentativas", "status": 429, "code": "rate_limited", "detail": "Tente novamente em 42 segundos.", "traceId": "…" }
```

## 11. Impacto no modelo de dados
`users.failed_login_count`, `users.lockout_end`, `users.lockout_count` (para progressão), `users.lockout_notified_at`.

## 12. Autorização e segurança
Os limites usam relógio injetável e são configuráveis por ambiente; nos testes de outras specs, os limites podem ser elevados por configuração **explícita** do host de teste (nunca desligados no código de produção).

## 13. Testes
| Caso | Tipo | Cobre |
|---|---|---|
| Cálculo de progressão do lockout | Unit | FR-02 |
| Políticas de rate limit por endpoint | Integração | AC-01, AC-02, AC-06 |
| Lockout e desbloqueio com relógio falso | Integração | AC-03–05 |
| Forwarded headers | Integração | AC-07 |
| Métricas | Integração | AC-08 |
| Varredura de logs | Integração | AC-09 |

## 14. Dependências e riscos
- Lockout permite **negação de serviço direcionada** (bloquear a conta de alguém). Mitigação: bloqueio temporário curto, progressão limitada, e-mail ao titular, e o reset de senha sempre funciona durante o bloqueio e o zera.
- Usuários atrás de NAT compartilhado podem atingir limites por IP → valores conservadores e configuráveis.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B |
