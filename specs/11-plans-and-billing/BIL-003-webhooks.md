# BIL-003 — Webhooks de pagamento

| Campo | Valor |
|---|---|
| ID | BIL-003 |
| Status | Em revisão |
| Release / Milestone | R1 / M8 |
| Dependências | BIL-002, BIL-004, OBS-001 |
| Última revisão | 2026-12-15 |

## 1. Objetivo
Receber eventos do provedor de pagamento com autenticidade verificada e processá-los exatamente uma vez em efeito, mesmo com reentregas, duplicatas e ordem trocada.

## 2. Contexto e escopo
- **Dentro:** endpoint de recebimento, verificação de assinatura com tolerância de tempo, caixa de entrada idempotente (`billing.webhook_events`), processamento, retries, reprocessamento manual.
- **Fora:** webhooks de saída para clientes (futuro).

## 3. Atores e pré-condições
| Ator | Pré-condições |
|---|---|
| Provedor (dev ou futuro real) | Possui o segredo de assinatura compartilhado |

## 4. Requisitos funcionais
| ID | Requisito | Prioridade |
|---|---|---|
| BIL-003.FR-01 | `POST /api/v1/billing/webhooks/{provider}` — anônimo, **sem** CSRF, sem cookies; autenticado exclusivamente pela assinatura. | MUST |
| BIL-003.FR-02 | Verificação delegada ao adaptador (`VerifyAndParseWebhook`) sobre o **corpo bruto** (bytes exatos). No adaptador dev: header `Nexora-Dev-Signature: t=<unix>,v1=<hex(HMAC-SHA256(secret, "<t>.<body>"))>`, comparação em tempo constante. | MUST |
| BIL-003.FR-03 | Tolerância de timestamp: ±5 min em relação ao relógio do servidor; fora → rejeitar (anti-replay). | MUST |
| BIL-003.FR-04 | Suporte a **dois segredos** válidos simultâneos (rotação). | SHOULD |
| BIL-003.FR-05 | Evento válido é inserido em `webhook_events` com `(provider, provider_event_id)` único. Se já existir → responder `200` imediatamente sem reprocessar (duplicata). | MUST |
| BIL-003.FR-06 | Resposta `200` após persistir o evento (rápida, < 1 s); o processamento ocorre **na mesma requisição** se possível, em transação separada da inserção, e falhas deixam o evento `Failed` para retry por job (backoff exponencial, até 8 tentativas, depois dead-letter visível em log/métrica). | MUST |
| BIL-003.FR-07 | Processamento aplica o evento normalizado (BIL-002.FR-08/09) com concorrência otimista na assinatura (`version`); conflito → retry. | MUST |
| BIL-003.FR-08 | Tipos de evento desconhecidos → `Ignored(unsupported_type)`, resposta 200. | MUST |
| BIL-003.FR-09 | Payload armazenado **minimizado** (só campos usados + ids), sem dados de cartão/endereço; `payload_minimized` retido 90 dias. | MUST |
| BIL-003.FR-10 | Assinatura inválida → `400 webhook.invalid_signature`, **nada** persistido em `webhook_events`; métrica `nexora.billing.webhook.rejected{reason}` e log de aviso (sem o corpo). | MUST |
| BIL-003.FR-11 | Limite de tamanho do corpo: 256 KB → 413. Rate limit por IP 120/min. | MUST |
| BIL-003.FR-12 | Comando operacional para reprocessar eventos `Failed` (CLI/admin script documentado em 15-deployment). | SHOULD |

## 5. Regras de negócio
BR-13. O id do evento do provedor é a chave de idempotência; `Idempotency-Key` HTTP não se aplica aqui.

## 6. NFR relevantes
NFR-CON-02, NFR-AVL-02, NFR-OBS-03, NFR-OBS-04.

## 7. Fluxos
```mermaid
sequenceDiagram
    participant P as Provedor
    participant A as API
    participant D as DB
    P->>A: POST /billing/webhooks/dev (raw body + assinatura)
    A->>A: verifica HMAC + timestamp
    alt inválida
        A-->>P: 400 webhook.invalid_signature
    else válida
        A->>D: INSERT webhook_events ON CONFLICT DO NOTHING
        alt duplicata
            A-->>P: 200 (sem reprocessar)
        else novo
            A->>D: tx: aplica à assinatura + histórico + auditoria; marca Processed
            A-->>P: 200
        end
    end
```

## 8. Cenários de erro e limites
| Situação | HTTP | Código / efeito |
|---|---|---|
| Sem header de assinatura / assinatura errada / corpo alterado | 400 | `webhook.invalid_signature` |
| Timestamp fora de ±5 min | 400 | `webhook.invalid_signature` (motivo `timestamp`) |
| Provedor não habilitado | 404 | `webhook.unknown_provider` |
| Corpo > 256 KB | 413 | `request.too_large` |
| Duplicata | 200 | Sem efeito |
| Org do evento inexistente/excluída | 200 | `Ignored(unknown_org)` + log de erro |
| Falha de processamento (ex.: banco) | 200 | Evento `Failed`, retry por job |
| Evento fora de ordem | 200 | `Ignored(stale)` |

## 9. Critérios de aceite
- **BIL-003.AC-01** — Dado webhook com assinatura válida, então 200, evento `Processed` e assinatura atualizada.
- **BIL-003.AC-02** — Dado corpo alterado após assinar (um byte), então 400 `webhook.invalid_signature` e nenhuma linha em `webhook_events`.
- **BIL-003.AC-03** — Dado timestamp de 6 min atrás (assinatura correta), então 400.
- **BIL-003.AC-04** — Dado o mesmo evento entregue 5 vezes (sequencial) e 5 vezes em paralelo, então uma única linha, um único efeito na assinatura, um único evento de auditoria; todas as respostas 200.
- **BIL-003.AC-05** — Dados `SubscriptionCanceled` (t2) entregue antes de `SubscriptionActivated` (t1 < t2), então o estado final é `Canceled`.
- **BIL-003.AC-06** — Dada falha injetada no processamento, então o evento fica `Failed` com `attempts=1`; o job de retry processa com sucesso depois (relógio falso) e marca `Processed`.
- **BIL-003.AC-07** — Dado tipo desconhecido, então 200 e `Ignored(unsupported_type)`.
- **BIL-003.AC-08** — Requisições de webhook não exigem CSRF nem cookies; uma requisição com cookies de sessão válidos e assinatura inválida continua sendo 400.
- **BIL-003.AC-09** — Com dois segredos configurados, assinaturas com qualquer um deles são aceitas; com segredo removido, rejeitadas.
- **BIL-003.AC-10** — Logs e `payload_minimized` não contêm o segredo, a assinatura completa nem campos fora da lista mínima.

## 10. Contratos
```
POST /api/v1/billing/webhooks/dev
Nexora-Dev-Signature: t=1765800000,v1=5f2b…
Content-Type: application/json
{ "id": "evt_dev_0001", "type": "subscription.activated", "created": 1765800000,
  "data": { "organizationId": "…", "subscriptionId": "sub_dev_…", "customerId": "cus_dev_…", "plan": "paid", "currentPeriodEnd": 1768478400 } }
→ 200 { "received": true }
```
O formato do payload dev é próprio do adaptador (BIL-004); o domínio só vê eventos normalizados.

## 11. Impacto no modelo de dados
`billing.webhook_events` com único `(provider, provider_event_id)`; índice `(status, received_at)` para o job de retry. Tabela global (sem RLS de tenant); acessada apenas pelo módulo Billing em caminho cross-tenant explícito (TEN-002), que define `app.org_id` antes de aplicar à assinatura.

## 12. Autorização e segurança
Ameaças: forjar eventos (HMAC), replay (timestamp + idempotência), DoS (limite de corpo + rate limit), evento de uma org alterando outra (verificação de ids, BIL-002 §12), vazamento de dados de pagamento (minimização).

## 13. Estratégia e casos de teste
| Caso | Tipo | Cobre |
|---|---|---|
| Verificação HMAC, tempo constante, tolerância, dois segredos | Unit | FR-02–04, AC-02, AC-03, AC-09 |
| Recebimento válido/inválido | Integração API | AC-01, AC-02, AC-08 |
| Duplicatas sequenciais e paralelas | Integração (concorrência) | AC-04 |
| Ordem trocada | Integração | AC-05 |
| Retry com falha injetada | Integração | AC-06 |
| Tipo desconhecido | Integração | AC-07 |
| Varredura de logs/payload | Integração | AC-10 |

## 14. Dependências e riscos
Risco: provedor real usa outro esquema de assinatura → encapsulado no adaptador; a suíte de contrato da porta (BIL-002.AC-09) cobre.

## 15. Histórico
| Data | Mudança | Motivo |
|---|---|---|
| 2026-12-15 | Criação | Fase B, lote 3 |
