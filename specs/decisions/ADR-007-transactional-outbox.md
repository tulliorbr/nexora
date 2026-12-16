# ADR-007 — Outbox transacional para e-mails e efeitos colaterais

| Campo | Valor |
|---|---|
| Status | Proposta |
| Data | 2026-12-15 |
| Specs relacionadas | ARCH-000 §9–§10, DATA-000 §3.6 e §6.3, NFR-CON-01, NFR-AVL-02/03, AUTH-001 (tempo uniforme) |

## Contexto
Operações precisam disparar e-mails (verificação, reset, convites, alertas) sem: (a) enviar e-mail de operação que sofreu rollback; (b) perder e-mail de operação confirmada; (c) deixar a latência do SMTP revelar existência de conta (NFR-SEC-07); (d) quebrar a operação se o SMTP cair.

## Decisão
1. Tabela `infra.outbox_messages` gravada **na mesma transação** da operação (`IEmailOutbox.Enqueue`).
2. `OutboxProcessor` (`BackgroundService`, conexão `nexora_system`): poll a cada 2 s, lote de 20 com `SELECT … FOR UPDATE SKIP LOCKED`, envio via **MailKit** (SMTP; Mailpit local), retry exponencial com jitter, máximo de 8 tentativas → `dead_lettered_at`. Garantia **at-least-once**; templates idempotentes do ponto de vista do usuário.
3. Contexto de trace W3C (`traceparent`) salvo com a mensagem e restaurado no envio (NFR-OBS-02).
4. Após o envio, o payload é reduzido (remove o link com token, DATA-000 §6.3).
5. Métrica `nexora.outbox.pending` e `nexora.outbox.dead_lettered`.
6. Sem broker de mensagens. Eventos de domínio entre módulos são in-process e síncronos dentro da transação (ADR-001); a outbox é só para efeitos externos.

## Alternativas consideradas
| Alternativa | Prós | Contras | Por que não |
|---|---|---|---|
| Enviar e-mail direto no handler | Simples | Rollback com e-mail enviado; latência revela contas; falha do SMTP quebra a operação | Viola NFR-CON-01/SEC-07 |
| Fila em memória (`Channel<T>`) | Rápido | Perde mensagens em reinício | NFR-AVL-01 |
| Broker (RabbitMQ) + MassTransit | Robusto | Infra extra; MassTransit v9 comercial | Desnecessário |
| Hangfire/Quartz | Agendamento pronto | Dependência e tabelas extras para um caso simples | `BackgroundService` basta |

## Consequências
- **Positivas:** atomicidade; resiliência a SMTP fora; tempo de resposta uniforme.
- **Negativas:** atraso de até ~2 s no envio; possibilidade de e-mail duplicado em falha após envio e antes da marcação (aceito).
- **Verificar:** rollback forçado não deixa mensagem; SMTP indisponível → retries → sucesso ao voltar; dead-letter após o limite; payload reduzido após envio; trace correlacionado.
