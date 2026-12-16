# BIL-004 — Adaptador de pagamento de desenvolvimento

| Campo | Valor |
|---|---|
| ID | BIL-004 |
| Status | Em revisão |
| Release / Milestone | R1 / M8 |
| Dependências | BIL-002, BIL-003 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Permitir exercitar ponta a ponta o fluxo de assinatura (checkout, renovação, falha, cancelamento, webhooks assinados) localmente e nos testes, sem provedor real e sem nenhuma chance de ser confundido com cobrança verdadeira.

## 2. Contexto e escopo
- **Dentro:** `DevPaymentProvider` (implementação de `IPaymentProvider`), página de checkout simulada, portal simulado, simulador de webhooks (emite eventos assinados para o endpoint de BIL-003), cenários de falha controláveis.
- **Fora:** qualquer coleta de dados de cartão — **proibida**, inclusive simulada (nenhum campo de cartão na página).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Desenvolvedor / testes E2E | Ambiente `Development` ou `Test`; `Billing:Provider=dev` |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| BIL-004.FR-01 | Registrado **somente** quando `ASPNETCORE_ENVIRONMENT` é `Development` ou `Test`; em outro ambiente, a aplicação não inicia com `Billing:Provider=dev` (BIL-002.AC-10) e as rotas `/dev-billing/**` não existem (404). | MUST |
| BIL-004.FR-02 | Página de checkout simulada em `/dev-billing/checkout/{sessionId}` (servida pela SPA, rota carregada só em builds de dev) com faixa fixa e destacada **"AMBIENTE DE DESENVOLVIMENTO — NENHUMA COBRANÇA REAL"**, resumo do plano e botões: "Simular pagamento aprovado", "Simular pagamento recusado", "Cancelar". Sem campos de cartão. | MUST |
| BIL-004.FR-03 | "Aprovado" → o adaptador emite `checkout.completed` + `subscription.activated` assinados para o próprio endpoint de webhook (via HTTP real para exercitar a verificação) e redireciona ao `successUrl`. | MUST |
| BIL-004.FR-04 | "Recusado" → nenhum evento de ativação; redireciona ao `cancelUrl` com `?checkout=failed`. | MUST |
| BIL-004.FR-05 | Simulador de eventos: endpoint dev `POST /api/v1/dev/billing/simulate` `{ organizationId, event: "renewed"|"payment_failed"|"canceled"|"cancel_scheduled"|"resumed", occurredAt?, duplicate?: n, outOfOrder?: bool }` — usado pelos testes E2E e manualmente; também exposto como painel na página do portal simulado. | MUST |
| BIL-004.FR-06 | Segredo do webhook dev gerado por ambiente (user-secrets / `.env`), nunca commitado; os testes usam segredo fixo de teste. | MUST |
| BIL-004.FR-07 | IDs gerados com prefixos `cs_dev_`, `sub_dev_`, `cus_dev_`, `evt_dev_` para deixar claro que são simulados. | MUST |
| BIL-004.FR-08 | Estado do provedor simulado persistido em tabela própria `billing.dev_provider_state` (sessões, assinaturas simuladas), para sobreviver a reinícios. | SHOULD |

## 5. Regras de negócio
O adaptador dev obedece ao mesmo contrato da porta (BIL-002.AC-09); qualquer atalho que ignore a verificação de assinatura é proibido.

## 6. NFR relevantes
NFR-ENV-03 (sem serviços externos), NFR-SEC-09.

## 7. Fluxos
Ver BIL-002 §7, com P = `DevPaymentProvider` e a página simulada.

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Rota dev acessada fora de Development/Test | 404 | `resource.not_found` |
| Sessão de checkout inexistente/expirada (1 h) | 404 | `resource.not_found` |
| Simulador com org sem assinatura dev | 409 | `billing.no_subscription` |

## 9. Critérios de aceite
- **BIL-004.AC-01** — Com ambiente `Production` (host de teste configurado assim), `/api/v1/dev/billing/simulate` e `/dev-billing/*` retornam 404 e o provedor `dev` não é registrável.
- **BIL-004.AC-02** — A página de checkout exibe a faixa de ambiente de desenvolvimento, não contém nenhum campo de entrada de cartão e é acessível (axe sem *serious/critical*).
- **BIL-004.AC-03** — E2E: Owner clica "Assinar Paid" → página simulada → "Aprovado" → volta à tela de plano → em até 30 s o plano exibido é Paid.
- **BIL-004.AC-04** — E2E: "Recusado" → plano continua Free e a UI mostra mensagem de falha.
- **BIL-004.AC-05** — Simular `payment_failed` → status PastDue na tela com aviso; simular `canceled` → volta a Free com banner de downgrade.
- **BIL-004.AC-06** — Simular com `duplicate: 3` produz um único efeito (BIL-003.AC-04 via fluxo dev).
- **BIL-004.AC-07** — Os webhooks emitidos pelo adaptador passam pela verificação real de assinatura (teste que troca o segredo do receptor faz o fluxo falhar).

## 10. Contratos
```
POST /api/v1/dev/billing/simulate   (Development/Test, requer sessão de Owner da org)
{ "organizationId": "…", "event": "payment_failed", "duplicate": 1, "outOfOrder": false }
→ 202 { "emittedEventIds": ["evt_dev_…"] }
```

## 11. Impacto no modelo de dados
`billing.dev_provider_state` (somente usado no modo dev; migration presente em todos os ambientes, tabela vazia fora de dev).

## 12. Autorização e segurança
Simulador exige sessão autenticada **e** `billing.manage` na org alvo, mesmo em dev (evita hábitos inseguros). Rotas registradas condicionalmente por ambiente; teste garante ausência fora de dev.

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Registro condicional por ambiente | Integração (host) | AC-01 |
| Página simulada (faixa, sem cartão, a11y) | Componente | AC-02 |
| Fluxos aprovado/recusado | E2E | AC-03, AC-04 |
| Simulador de estados | E2E + Integração | AC-05, AC-06 |
| Verificação real de assinatura | Integração | AC-07 |

## 14. Dependências e riscos
Risco: código dev vazar para produção futura → registro condicional + teste AC-01 + build de produção da SPA exclui a rota `/dev-billing` (tree-shaking por flag de build).

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
