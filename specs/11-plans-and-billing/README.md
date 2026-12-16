# 11 — Planos e billing: visão geral

| Campo | Valor |
|---|---|
| Status | Em revisão |
| Última revisão | 2026-12-15 |
| ADR relacionado (Fase C) | ADR-008 (abstração de pagamento e adaptador de desenvolvimento) |

## 1. Specs desta área

| ID | Spec | Release | Milestone |
|---|---|---|---|
| [BIL-001](BIL-001-plans-and-limits.md) | Planos e limites | R1 | M8 (verificação de limites usada desde M4/M6) |
| [BIL-002](BIL-002-payment-provider-abstraction.md) | Abstração de provedor de pagamento e ciclo da assinatura | R1 | M8 |
| [BIL-003](BIL-003-webhooks.md) | Webhooks de pagamento | R1 | M8 |
| [BIL-004](BIL-004-dev-payment-adapter.md) | Adaptador de pagamento de desenvolvimento | R1 | M8 |

## 2. Visão
- Cobrança **por organização** (P-09), um plano Paid único (D-006).
- O R1 **não** integra com um provedor real: o adaptador `DevPaymentProvider` simula checkout, portal e webhooks assinados. Ele é claramente identificado e só existe em Development/Test (BIL-004).
- Um adaptador Stripe futuro implementa a mesma porta (`IPaymentProvider`) sem mudar o domínio.
- A **fonte de verdade** do estado da assinatura são os webhooks (eventos do provedor), não o retorno do navegador após o checkout.

```mermaid
flowchart LR
    UI[SPA: tela Plano] -->|POST checkout| API
    API -->|IPaymentProvider.CreateCheckout| P{{Provedor<br/>Dev ou Stripe futuro}}
    P -->|URL de checkout| UI
    UI -->|usuário paga| P
    P -->|webhook assinado| WH[POST /api/v1/billing/webhooks/:provider]
    WH -->|valida assinatura + idempotência| INBOX[(billing.webhook_events)]
    INBOX -->|processa| SUB[(billing.subscriptions)]
    SUB -->|plano efetivo| LIM[Verificação de limites BIL-001]
```

## 3. Modelo (visão)
```mermaid
erDiagram
    PLANS ||--o{ PLAN_LIMITS : define
    PLANS ||--o{ SUBSCRIPTIONS : "plano contratado"
    ORGANIZATIONS ||--o| SUBSCRIPTIONS : tem
    SUBSCRIPTIONS ||--o{ SUBSCRIPTION_HISTORY : registra
    WEBHOOK_EVENTS }o--o| SUBSCRIPTIONS : atualiza
    PLANS { text code PK "free|paid" text name bool is_public int price_cents text currency }
    PLAN_LIMITS { text plan_code FK text limit_key "members|teams|auditRetentionDays" int value }
    SUBSCRIPTIONS { uuid organization_id PK text plan_code text status "Free|Active|PastDue|Canceled" text provider text provider_customer_id text provider_subscription_id timestamptz current_period_end bool cancel_at_period_end timestamptz downgraded_at timestamptz last_provider_event_at int version }
    SUBSCRIPTION_HISTORY { uuid id PK uuid organization_id text from_plan text to_plan text from_status text to_status text cause timestamptz occurred_at }
    WEBHOOK_EVENTS { uuid id PK text provider text provider_event_id text event_type timestamptz provider_created_at jsonb payload_minimized text status "Received|Processed|Ignored|Failed" int attempts text last_error timestamptz received_at timestamptz processed_at }
```
Schema `billing`. Índice único `(provider, provider_event_id)` em `webhook_events`.

## 4. Códigos de erro da área
| Código | HTTP | Significado |
|---|---|---|
| `plan.limit_reached` | 409 | Operação excederia um limite do plano (`limit`, `current`, `max` em extensões) |
| `billing.already_subscribed` | 409 | Checkout solicitado para org já com assinatura `Active` |
| `billing.provider_unavailable` | 503 | Provedor indisponível |
| `billing.no_subscription` | 409 | Cancelamento/portal sem assinatura |
| `webhook.invalid_signature` | 400 | Assinatura ausente/inválida ou timestamp fora da tolerância |
| `webhook.unknown_provider` | 404 | Provedor não habilitado |
