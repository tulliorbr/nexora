# ADR-008 — Abstração de pagamento e adaptador de desenvolvimento

| Campo | Valor |
|---|---|
| Status | Proposta |
| Data | 2026-12-15 |
| Specs relacionadas | BIL-001…004, DATA-000 §3.5, BR-08, BR-13 |

## Contexto
O R1 precisa de planos Free/Paid, upgrade e webhooks com validação de assinatura e idempotência, **sem** integração real de pagamento. A integração futura mais provável é o Stripe.

## Decisão
1. Interface `IPaymentProvider` em `Billing.Application`:
   - `CreateCheckoutAsync(orgId, planId, returnUrls)` → `{ providerSessionId, redirectUrl }`;
   - `CancelSubscriptionAsync(providerSubscriptionId, atPeriodEnd)`;
   - `VerifyAndParseWebhook(headers, rawBody)` → `ProviderEvent { id, type, occurredAt, subscriptionRef, orgRef, planRef, status, periodEnd }` ou erro de assinatura.
   O domínio de Billing reage a `ProviderEvent` normalizado, nunca a payloads específicos.
2. **`DevPaymentProvider`** (claramente identificado; registrado só quando `Billing:Provider=Dev`):
   - checkout simulado em `/dev/billing/checkout/{sessionId}`, página servida pela API com faixa "AMBIENTE DE DESENVOLVIMENTO — nenhum pagamento real", com botões "Aprovar", "Recusar" e "Falha de pagamento posterior";
   - ao clicar, gera um evento e o **entrega por HTTP ao próprio endpoint de webhook** (`POST /api/v1/billing/webhooks/dev`), assinado com **HMAC-SHA256** no esquema `Nexora-Signature: t=<unix>,v1=<hex>` sobre `"{t}.{rawBody}"`, tolerância de 5 min, comparação em tempo constante. Isso exercita o mesmo caminho que um provedor real usaria;
   - comando `Nexora.Tools billing replay <eventId>` para testar duplicatas manualmente.
3. Webhook: endpoint anônimo, `[SkipAntiforgery]`, corpo bruto lido antes do model binding, limite de 64 KB, rate limit próprio; processamento em transação `nexora_system`: `INSERT billing.webhook_events` (UQ `(provider, provider_event_id)`; conflito → 200 "já processado") → aplica a transição de assinatura → auditoria `actor_type=payment_provider`. Eventos com `occurred_at` anterior a `last_provider_event_at` são marcados `Ignored`.
4. Respostas: assinatura inválida → `400 billing.webhook_signature_invalid` (sem detalhes); duplicado → `200`; erro interno → `500` (o provedor reenvia).
5. Adaptador Stripe futuro: `StripePaymentProvider` usando o SDK oficial (`Stripe.net`) e `EventUtility.ConstructEvent` para a assinatura. Sem mudanças no domínio.

## Alternativas consideradas
| Alternativa | Prós | Contras | Por que não |
|---|---|---|---|
| Integrar Stripe test mode já | Realista | Conta externa e segredos; testes dependentes de rede | Fora do R1 e de NFR-ENV-03 |
| Flag no banco "plano pago" sem fluxo | Trivial | Não exercita webhooks, assinatura nem idempotência | Requisito do prompt |
| Simular o webhook chamando o handler direto | Simples | Pula a verificação de assinatura e o endpoint real | O caminho HTTP real é o que deve ser testado |

## Consequências
- **Positivas:** fluxos de upgrade, falha e duplicata testáveis ponta a ponta localmente; troca de provedor isolada.
- **Negativas:** o modelo de eventos normalizado pode precisar de ajustes quando o Stripe entrar.
- **Verificar:** assinatura inválida, timestamp fora da tolerância, corpo adulterado, duplicata (inclusive paralela), evento fora de ordem; o adaptador Dev não é registrado fora de `Development`/`Test` sem a flag explícita.
