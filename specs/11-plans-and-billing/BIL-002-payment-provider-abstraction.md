# BIL-002 — Abstração de provedor de pagamento e ciclo da assinatura

| Campo | Valor |
|---|---|
| ID | BIL-002 |
| Status | Em revisão |
| Release / Milestone | R1 / M8 |
| Dependências | BIL-001, BIL-003, BIL-004, AUTHZ-001 (`billing.manage`) |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Isolar o domínio de assinaturas de qualquer provedor de pagamento por meio de uma porta (`IPaymentProvider`), permitindo trocar o adaptador de desenvolvimento por um real (ex.: Stripe) sem alterar regras de negócio.

## 2. Contexto e escopo
- **Dentro:** porta e operações, máquina de estados da assinatura (FLOW-000 §3.6), endpoints de checkout/cancelamento/portal, aplicação de eventos normalizados vindos dos webhooks, seleção do adaptador por configuração.
- **Fora:** adaptador Stripe (futuro), emissão de nota fiscal, impostos, reembolsos, proration.

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Owner | `billing.manage` |
| Provedor de pagamento | Envia webhooks (BIL-003) |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| BIL-002.FR-01 | Porta `IPaymentProvider` com: `CreateCheckoutSession(org, plan, successUrl, cancelUrl)`, `CreatePortalSession(org, returnUrl)`, `CancelAtPeriodEnd(subscriptionRef)`, `ResumeSubscription(subscriptionRef)`, `VerifyAndParseWebhook(headers, rawBody) → ProviderEvent`. | MUST |
| BIL-002.FR-02 | Eventos normalizados de domínio: `CheckoutCompleted`, `SubscriptionActivated`, `SubscriptionRenewed`, `PaymentFailed`, `SubscriptionCanceled`, `SubscriptionCancelScheduled`, `SubscriptionResumed`; cada um com `providerEventId`, `occurredAt` (do provedor), `organizationId` (de metadados/`client_reference_id`), `providerSubscriptionId`, `currentPeriodEnd`. | MUST |
| BIL-002.FR-03 | Adaptador selecionado por `Billing:Provider` (`dev` no R1). Inicialização falha se `dev` for configurado fora de Development/Test (BIL-004). | MUST |
| BIL-002.FR-04 | `POST /orgs/{orgId}/billing/checkout` (Owner) cria a sessão e retorna `checkoutUrl`; aceita `Idempotency-Key`. Org com assinatura `Active` → 409 `billing.already_subscribed`. | MUST |
| BIL-002.FR-05 | Retorno do checkout (`/o/{slug}/settings/plan?checkout=success`) **não** altera estado; a UI faz polling de `GET /plan` (até 30 s) aguardando o webhook. | MUST |
| BIL-002.FR-06 | `POST /orgs/{orgId}/billing/cancel` agenda cancelamento no fim do período (`cancel_at_period_end=true`); `POST /orgs/{orgId}/billing/resume` desfaz antes do fim. O estado só muda de fato ao chegar o webhook correspondente; a API marca a intenção e responde 202. | MUST |
| BIL-002.FR-07 | `POST /orgs/{orgId}/billing/portal` retorna URL do portal do provedor (no dev: página simulada). | SHOULD |
| BIL-002.FR-08 | Aplicação de eventos à assinatura segue a máquina de estados; transição inválida → evento marcado `Ignored` com motivo (não falha). | MUST |
| BIL-002.FR-09 | **Eventos fora de ordem:** um evento com `occurredAt` anterior a `last_provider_event_at` da assinatura não regride o estado; é registrado como `Ignored(stale)`. | MUST |
| BIL-002.FR-10 | `PastDue`: plano efetivo continua `paid` por 7 dias de tolerância (configurável) a partir do primeiro `PaymentFailed`; depois, se não houver `SubscriptionRenewed`, transita para `Canceled` (job) e a org volta a `free` com `downgraded_at` (AUD-003.FR-05). | MUST |
| BIL-002.FR-11 | Toda transição grava `subscription_history` e auditoria `subscription.*` na mesma transação. E-mail ao Owner em `PaymentFailed` e `Canceled` (outbox). | MUST |
| BIL-002.FR-12 | Falhas do provedor nas chamadas síncronas → 503 `billing.provider_unavailable`, com retry pelo cliente; timeouts de 10 s e circuit breaker simples (resiliência do `HttpClient`). | MUST |

## 5. Regras de negócio
- Org criada nasce com assinatura `Free` (TEN-001).
- Excluir org (TEN-005) com assinatura `Active` exige cancelamento prévio via provedor; `PendingDeletion` dispara `CancelAtPeriodEnd` automaticamente.
- Nenhum dado de cartão trafega ou é armazenado na Nexora; só IDs de cliente/assinatura do provedor.

## 6. NFR relevantes
NFR-CON-01/04, NFR-AVL-03, NFR-SEC-09 (segredos do provedor fora do repo).

## 7. Fluxos
```mermaid
sequenceDiagram
    actor O as Owner
    participant S as SPA
    participant A as API
    participant P as Provedor (Dev)
    O->>S: "Assinar Paid"
    S->>A: POST /billing/checkout (Idempotency-Key)
    A->>P: CreateCheckoutSession(org, paid)
    P-->>A: checkoutUrl
    A-->>S: 200 { checkoutUrl }
    S->>P: redireciona
    O->>P: confirma pagamento (simulado)
    P->>A: webhook CheckoutCompleted + SubscriptionActivated (assinado)
    A->>A: valida, idempotência, aplica → Active
    P-->>S: redireciona ?checkout=success
    S->>A: polling GET /plan → plan=paid
```

## 8. Cenários de erro e limites
| Situação | HTTP | Código |
|---|---|---|
| Não-Owner chama checkout/cancel/resume/portal | 403 | `authz.forbidden` |
| Checkout com assinatura ativa | 409 | `billing.already_subscribed` |
| Cancel/resume/portal sem assinatura | 409 | `billing.no_subscription` |
| Provedor indisponível | 503 | `billing.provider_unavailable` |
| Org em `PendingDeletion` | 409 | `org.pending_deletion` (TEN-005) |

## 9. Critérios de aceite
- **BIL-002.AC-01** — Dado Owner de org Free, quando inicia checkout, então recebe `checkoutUrl` e a assinatura continua `Free` até o webhook.
- **BIL-002.AC-02** — Dado webhook `SubscriptionActivated` válido, então a assinatura fica `Active`, plano efetivo `paid`, histórico e auditoria gravados.
- **BIL-002.AC-03** — Dado `PaymentFailed`, então status `PastDue`, plano efetivo ainda `paid`; após 7 dias + 1 min sem renovação (relógio falso), o job leva a `Canceled`, plano `free` e `downgraded_at` preenchido.
- **BIL-002.AC-04** — Dado `SubscriptionActivated` com `occurredAt` anterior ao último evento aplicado (`SubscriptionCanceled`), então o estado permanece `Canceled` e o evento fica `Ignored(stale)`.
- **BIL-002.AC-05** — Dado cancelamento agendado e depois `resume` antes do fim do período, então `cancel_at_period_end=false` após o webhook.
- **BIL-002.AC-06** — Dois POSTs de checkout com a mesma `Idempotency-Key` retornam a mesma resposta e criam uma única sessão no provedor.
- **BIL-002.AC-07** — Admin e Member recebem 403 em checkout/cancel/resume/portal.
- **BIL-002.AC-08** — Provedor fake configurado para falhar → 503 `billing.provider_unavailable`; nenhum estado alterado.
- **BIL-002.AC-09** — Teste de contrato da porta: a mesma suíte de comportamento roda contra o `DevPaymentProvider` (e futuramente contra o adaptador Stripe em modo teste, fora da suíte padrão).
- **BIL-002.AC-10** — Configurar `Billing:Provider=dev` com ambiente `Production` faz a aplicação falhar ao iniciar com mensagem clara.

## 10. Contratos
```
POST /api/v1/orgs/{orgId}/billing/checkout   (exige reautenticação recente — AUTH-010)   { "plan": "paid" }  → 200 { "checkoutUrl": "https://localhost:5173/dev-billing/checkout/cs_…" }
POST /api/v1/orgs/{orgId}/billing/cancel     (exige reautenticação recente — AUTH-010)     → 202
POST /api/v1/orgs/{orgId}/billing/resume     → 202
POST /api/v1/orgs/{orgId}/billing/portal     → 200 { "portalUrl": "…" }
```

## 11. Impacto no modelo de dados
`billing.subscriptions`, `billing.subscription_history` (README §3), `billing.idempotency` via mecanismo geral de `Idempotency-Key` (12-api-contracts §7).

## 12. Autorização e segurança
Permissão `billing.manage` (Owner). `organizationId` dos eventos vem de metadados que **a própria API** enviou ao criar o checkout; ao aplicar, confere que `providerSubscriptionId`/`providerCustomerId` batem com a assinatura da org quando já existirem (evita um evento de outra org alterar esta).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Máquina de estados (transições válidas/inválidas, stale) | Unit | FR-08, FR-09, AC-04 |
| Tolerância de PastDue | Unit + Integração (relógio) | FR-10, AC-03 |
| Checkout/cancel/resume com provedor dev | Integração API | AC-01, AC-02, AC-05 |
| Idempotência de checkout | Integração | AC-06 |
| Autorização | Integração | AC-07 |
| Falha do provedor | Integração (fake com falha) | AC-08 |
| Suíte de contrato da porta | Integração | AC-09 |
| Guarda de ambiente | Integração (host) | AC-10 |

## 14. Dependências e riscos
Risco: modelar a porta à imagem de um provedor específico. Mitigação: eventos normalizados e suíte de contrato; revisão quando o adaptador Stripe for escrito.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
